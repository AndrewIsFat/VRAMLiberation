using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
namespace GraphicsMemory.Core;

public enum ChangeKind { Raise, Undo, Default }
public enum ChangeStatus { Started, Done, RolledBack, Failed }
public enum RestoreOutcome { Created, Skipped, OnePerDay, Off, Failed }

/// <summary>What the helper reports. The numbers are its exit codes.</summary>
public enum HelperResult { Done = 0, NoRestorePointToday = 10, RestoreOff = 11, RestoreFailed = 12, BadRequest = 20, BackupFailed = 21, WriteFailedUndone = 22, WriteFailed = 23, NotFound = 24, FolderNotSafe = 25, Unexpected = 30 }

public sealed record RestorePoint(RestoreOutcome Outcome, long? Sequence = null, DateTime? Time = null);

public sealed record ChangeRecord
{
    public required string Id { get; init; }
    public required DateTime Time { get; init; }
    public required ChangeKind Kind { get; init; }
    public required LimitState Before { get; init; }
    public required LimitState After { get; init; }
    public RestorePoint Restore { get; init; } = new(RestoreOutcome.Skipped);
    public ChangeStatus Status { get; init; } = ChangeStatus.Started;
    /// <summary>For an undo: the change it undid.</summary>
    public string? Undid { get; init; }
}

public interface IRestorePoints { RestorePoint Create(string description); }

/// <summary>The app's own backups: one small file per change.</summary>
public sealed partial class BackupFolder(string folder)
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public string Folder => folder;
    public static string Default => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GraphicsMemory");

    [GeneratedRegex(@"\A\d{8}-\d{6}(-\d{1,3})?\z")] private static partial Regex IdPattern();
    public static bool IsId(string? id) => id is not null && IdPattern().IsMatch(id);

    public string NewId(DateTime now)
    {
        var id = now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        if (!File.Exists(File_(id))) return id;
        for (var i = 1; i < 1000; i++) if (!File.Exists(File_($"{id}-{i}"))) return $"{id}-{i}";
        throw new IOException("Too many backups");
    }
    string File_(string id) => Path.Combine(folder, id + ".json");

    public void Save(ChangeRecord r)
    {
        if (!IsId(r.Id)) throw new ArgumentException("Bad id");
        var file = File_(r.Id); var tmp = file + ".tmp";
        using (var s = new FileStream(tmp, FileMode.Create, FileAccess.Write)) { JsonSerializer.Serialize(s, r, Json); s.Flush(true); }
        File.Move(tmp, file, true);
    }

    public ChangeRecord? Load(string id)
    {
        if (!IsId(id) || !File.Exists(File_(id))) return null;
        try { return JsonSerializer.Deserialize<ChangeRecord>(File.ReadAllText(File_(id)), Json) is { } r && r.Id == id ? r : null; }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Newest first. Unreadable files are left out.</summary>
    public IReadOnlyList<ChangeRecord> All()
    {
        if (!Directory.Exists(folder)) return [];
        try { return [.. Directory.EnumerateFiles(folder, "*.json").Select(f => Load(Path.GetFileNameWithoutExtension(f))).OfType<ChangeRecord>().OrderByDescending(r => r.Time).ThenByDescending(r => r.Id, StringComparer.Ordinal)]; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }
}

public sealed record HelperRequest(ChangeKind Kind, Pair? Pair = null, string? Id = null, bool SkipRestorePoint = false)
{
    const string Skip = "--without-restore-point";
    /// <summary>Accepts only: raise F C, undo ID, default. Anything else gives null.</summary>
    public static HelperRequest? Parse(IReadOnlyList<string> a)
    {
        var skip = a.Count > 0 && a[^1] == Skip;
        var n = skip ? a.Count - 1 : a.Count;
        if (n == 3 && a[0] == "raise" && Percent(a[1]) is { } f && Percent(a[2]) is { } c && Limits.IsAllowed(new(f, c))) return new(ChangeKind.Raise, new(f, c), null, skip);
        if (n == 2 && a[0] == "undo" && BackupFolder.IsId(a[1])) return new(ChangeKind.Undo, null, a[1], skip);
        if (n == 1 && a[0] == "default") return new(ChangeKind.Default, null, null, skip);
        return null;
        static int? Percent(string s) => s.Length is 1 or 2 && s.All(char.IsAsciiDigit) ? int.Parse(s) : null;
    }
    public string[] ToArgs() => [.. Kind switch { ChangeKind.Raise => new[] { "raise", $"{Pair!.Value.Frag}", $"{Pair.Value.Cap}" }, ChangeKind.Undo => ["undo", Id!], _ => ["default"] }, .. SkipRestorePoint ? [Skip] : Array.Empty<string>()];
}

/// <summary>Backup, restore point, write, read back, and put back if something fails. Runs inside the helper.</summary>
public sealed class ChangeEngine(ILimitStore store, BackupFolder backups, IRestorePoints restore, Func<DateTime>? clock = null)
{
    readonly Func<DateTime> _now = clock ?? (() => DateTime.Now);

    public HelperResult Run(HelperRequest q)
    {
        var before = store.Read();
        LimitState target;
        switch (q.Kind)
        {
            case ChangeKind.Raise when q.Pair is { } p && Limits.IsAllowed(p): target = new(true, StoredValue.Dword(p.Frag), StoredValue.Dword(p.Cap)); break;
            case ChangeKind.Default: target = LimitState.Untouched; break;
            case ChangeKind.Undo:
                if (q.Id is null || backups.Load(q.Id) is not { Status: ChangeStatus.Done } old) return HelperResult.NotFound;
                target = old.Before; break;
            default: return HelperResult.BadRequest;
        }
        var now = _now();
        ChangeRecord rec;
        try
        {
            rec = new() { Id = backups.NewId(now), Time = now, Kind = q.Kind, Before = before, After = target, Undid = q.Id };
            backups.Save(rec);
            if (backups.Load(rec.Id) is not { } check || !check.Before.SameValues(before)) return HelperResult.BackupFailed;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return HelperResult.BackupFailed; }

        if (!q.SkipRestorePoint)
        {
            var point = restore.Create("Before Graphics Memory change");
            if (point.Outcome != RestoreOutcome.Created)
            {
                TrySave(rec with { Restore = point, Status = ChangeStatus.RolledBack });
                return point.Outcome switch { RestoreOutcome.OnePerDay => HelperResult.NoRestorePointToday, RestoreOutcome.Off => HelperResult.RestoreOff, _ => HelperResult.RestoreFailed };
            }
            rec = rec with { Restore = point };
            if (!TrySave(rec)) return HelperResult.BackupFailed;
        }

        try
        {
            Put(target);
            if (!store.Read().SameValues(target)) throw new IOException("Values read back differ");
            backups.Save(rec with { Status = ChangeStatus.Done }); // no change without a backup that can undo it
            return HelperResult.Done;
        }
        catch (Exception)
        {
            var back = false;
            try { Put(before); back = store.Read().SameValues(before); } catch (Exception) { }
            TrySave(rec with { Status = back ? ChangeStatus.RolledBack : ChangeStatus.Failed });
            return back ? HelperResult.WriteFailedUndone : HelperResult.WriteFailed;
        }
    }

    void Put(LimitState s)
    {
        store.Write(LimitNames.Frag, s.Frag);
        store.Write(LimitNames.Cap, s.Cap);
        if (!s.KeyExists) store.DeleteKeyIfEmpty();
    }
    bool TrySave(ChangeRecord r) { try { backups.Save(r); return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; } }
}
