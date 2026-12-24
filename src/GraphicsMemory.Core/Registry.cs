using Microsoft.Win32;
namespace GraphicsMemory.Core;

/// <summary>One registry value exactly as found, so it can be put back exactly.</summary>
public sealed record StoredValue(bool Exists, string? Kind = null, string? Data = null)
{
    public static readonly StoredValue Missing = new(false);
    public static StoredValue Dword(int v) => new(true, nameof(RegistryValueKind.DWord), v.ToString(System.Globalization.CultureInfo.InvariantCulture));
    /// <summary>The percentage, or null if missing or not a DWORD.</summary>
    public int? Number => Exists && Kind == nameof(RegistryValueKind.DWord) && int.TryParse(Data, out var n) ? n : null;
}

public sealed record LimitState(bool KeyExists, StoredValue Frag, StoredValue Cap, DateTime? LastWrite = null)
{
    public static readonly LimitState Untouched = new(false, StoredValue.Missing, StoredValue.Missing);
    public bool IsDefault => !Frag.Exists && !Cap.Exists;
    /// <summary>What Windows uses: the value, or its own default if the value is missing or unusable.</summary>
    public Pair Effective => new(Use(Frag, Limits.Default.Frag), Use(Cap, Limits.Default.Cap));
    /// <summary>A value is there but has the wrong type or makes no sense.</summary>
    public bool Odd => Bad(Frag) || Bad(Cap);
    static bool Bad(StoredValue v) => v.Exists && v.Number is not (>= 0 and <= 100);
    static int Use(StoredValue v, int d) => v.Number is >= 0 and <= 100 and var n ? n : d;
    public bool SameValues(LimitState o) => Frag == o.Frag && Cap == o.Cap;
}

public interface ILimitStore
{
    LimitState Read();
    /// <summary>Writes one of the two values, or deletes it if it did not exist.</summary>
    void Write(string name, StoredValue value);
    void DeleteKeyIfEmpty();
}

public static class LimitNames
{
    public const string Path = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers\MemoryManager";
    public const string Frag = "VideoMemoryFragmentationBuffer", Cap = "ProcessBudgetCapBuffer";
}

/// <summary>The real thing. Tests give it a scratch key instead.</summary>
public sealed class RegistryLimitStore(RegistryKey root, string path) : ILimitStore
{
    public static RegistryLimitStore Windows() => new(RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64), LimitNames.Path);

    public LimitState Read()
    {
        using var k = root.OpenSubKey(path);
        return k is null ? LimitState.Untouched : new(true, Get(k, LimitNames.Frag), Get(k, LimitNames.Cap), Native.LastWrite(k));
    }

    static StoredValue Get(RegistryKey k, string name)
    {
        var v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (v is null) return StoredValue.Missing;
        var kind = k.GetValueKind(name);
        return new(true, kind.ToString(), v switch
        {
            byte[] b => Convert.ToBase64String(b),
            string[] s => System.Text.Json.JsonSerializer.Serialize(s),
            _ => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)
        });
    }

    public void Write(string name, StoredValue value)
    {
        if (name is not (LimitNames.Frag or LimitNames.Cap)) throw new ArgumentException("Unknown value");
        if (!value.Exists) { using var d = root.OpenSubKey(path, true); d?.DeleteValue(name, false); return; }
        var kind = Enum.Parse<RegistryValueKind>(value.Kind!);
        object data = kind switch
        {
            RegistryValueKind.DWord => int.Parse(value.Data!, System.Globalization.CultureInfo.InvariantCulture),
            RegistryValueKind.QWord => long.Parse(value.Data!, System.Globalization.CultureInfo.InvariantCulture),
            RegistryValueKind.String or RegistryValueKind.ExpandString => value.Data ?? "",
            RegistryValueKind.MultiString => System.Text.Json.JsonSerializer.Deserialize<string[]>(value.Data!)!,
            RegistryValueKind.Binary => Convert.FromBase64String(value.Data!),
            _ => throw new InvalidDataException("Unknown type")
        };
        using var k = root.CreateSubKey(path, true);
        k.SetValue(name, data, kind);
    }

    public void DeleteKeyIfEmpty()
    {
        using (var k = root.OpenSubKey(path)) if (k is null || k.ValueCount > 0 || k.SubKeyCount > 0) return;
        root.DeleteSubKey(path, false);
    }
}
