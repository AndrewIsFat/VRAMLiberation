using System.Diagnostics;
namespace GraphicsMemory.Core;

public enum AppKind { Windows, Overlay, Game, App, Self }
public enum AppAction { None, Close, End, OpenOther }
public enum Choice { Ask, Always, Never, Game }

/// <summary>What is known about one running process.</summary>
public sealed record Facts(int Pid, string Exe, string? Path = null, string? Description = null, string? Product = null, string? Company = null, string? StoreName = null, bool WindowsPart = false, bool? Elevated = null, long Started = 0);

/// <summary>One app as shown: all its processes added up.</summary>
public sealed record AppUse
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required AppKind Kind { get; init; }
    public required double MB { get; init; }
    public string Note { get; init; } = "";
    public AppAction Action { get; init; }
    /// <summary>What "Open ..." opens.</summary>
    public string? Opens { get; init; }
    public bool Selected { get; init; }
    /// <summary>Not in the built-in list, so the user can say what to do with it.</summary>
    public bool AskChoice { get; init; }
    public Choice Choice { get; init; }
    public bool Movable { get; init; }
    public string? Path { get; init; }
    public IReadOnlyList<Native.ProcessId> Processes { get; init; } = [];
}

/// <summary>Better names and hints for common apps. Apps that are not here work too.</summary>
public sealed record Known(string Name, AppKind Kind, string Note, AppAction Action, bool Selected = true, bool Movable = false, string? Opens = null)
{
    static readonly Known Browser = new("", AppKind.App, "Web browser", AppAction.Close, true, true);
    static readonly Known Nvidia = new("NVIDIA overlay", AppKind.Overlay, "Turn off in NVIDIA App", AppAction.OpenOther, Opens: "NVIDIA App");
    static readonly Known Amd = new("AMD overlay and Instant Replay", AppKind.Overlay, "Turn off in AMD Software", AppAction.OpenOther, Opens: "AMD Software");
    static readonly Known Intel = new("Intel graphics overlay", AppKind.Overlay, "Turn off in Intel Graphics Software", AppAction.OpenOther, Opens: "Intel Graphics Software");
    static readonly Known Steam = new("Steam", AppKind.App, "Some games need Steam to run", AppAction.Close, false);
    static readonly Known Epic = new("Epic Games Launcher", AppKind.App, "Some games need it to run", AppAction.Close, false);
    static readonly Known Keep = new("", AppKind.App, "Shows your frame rate", AppAction.None, false);
    static readonly Known Medal = new("Medal", AppKind.Overlay, "Clips aren\u2019t recorded while it\u2019s closed", AppAction.Close);
    static readonly Dictionary<string, Known> List = new(StringComparer.OrdinalIgnoreCase)
    {
        ["NVIDIA Overlay"] = Nvidia, ["nvsphelper64"] = Nvidia, ["NVIDIA Share"] = Nvidia,
        ["AMDRSServ"] = Amd, ["RadeonSoftware"] = Amd, ["AMDRSSrcExt"] = Amd,
        ["ArcControlAssist"] = Intel, ["IntelGraphicsSoftware"] = Intel,
        ["Medal"] = Medal, ["MedalEncoder"] = Medal,
        ["GameBar"] = new("Xbox Game Bar", AppKind.Overlay, "Turn off in Settings", AppAction.OpenOther, Opens: "Settings"),
        ["obs64"] = new("OBS Studio", AppKind.Overlay, "Closing it stops recordings and streams", AppAction.Close, false),
        ["brave"] = Browser with { Name = "Brave" }, ["chrome"] = Browser with { Name = "Chrome" }, ["msedge"] = Browser with { Name = "Microsoft Edge" }, ["firefox"] = Browser with { Name = "Firefox" },
        ["opera"] = Browser with { Name = "Opera" }, ["vivaldi"] = Browser with { Name = "Vivaldi" },
        ["claude"] = new("Claude", AppKind.App, "Closing it stops running tasks", AppAction.Close, false),
        ["Discord"] = new("Discord", AppKind.App, "Closing it ends voice chats", AppAction.Close, false),
        ["parsecd"] = new("Parsec", AppKind.App, "Closing it ends remote sessions", AppAction.Close, false),
        ["AnyDesk"] = new("AnyDesk", AppKind.App, "Closing it ends remote sessions", AppAction.Close, false),
        ["steam"] = Steam, ["steamwebhelper"] = Steam, ["EpicGamesLauncher"] = Epic, ["EpicWebHelper"] = Epic,
        ["Spotify"] = new("Spotify", AppKind.App, "Closing it stops your music", AppAction.Close, false),
        ["PhoneExperienceHost"] = new("Phone Link", AppKind.App, "Background app", AppAction.Close),
        ["MSIAfterburner"] = Keep with { Name = "MSI Afterburner" }, ["RTSS"] = Keep with { Name = "RivaTuner Statistics Server" }, ["RTSSHooksLoader64"] = Keep with { Name = "RivaTuner Statistics Server" }, ["EncoderServer"] = Keep with { Name = "RivaTuner Statistics Server" },
        ["nvcontainer"] = new("NVIDIA services", AppKind.Windows, "", AppAction.None), ["NVDisplay.Container"] = new("NVIDIA services", AppKind.Windows, "", AppAction.None),
    };
    static readonly Known PowerToys = new("PowerToys", AppKind.App, "Background app", AppAction.Close);
    public static Known? Find(string exe) => List.TryGetValue(exe, out var k) ? k : exe.StartsWith("PowerToys", StringComparison.OrdinalIgnoreCase) ? PowerToys : null;
}

public sealed record Grouped(IReadOnlyList<AppUse> Apps, IReadOnlyList<(string Name, double MB)> WindowsParts, double WindowsMB, double SystemMB)
{
    public double Sum(AppKind k) => Apps.Where(a => a.Kind == k).Sum(a => a.MB);
}

public static class AppGrouper
{
    static readonly string[] GameFolders = [@"\steamapps\common\", @"\Epic Games\", @"\XboxGames\", @"\GOG Galaxy\Games\", @"\GOG Games\", @"\EA Games\", @"\Ubisoft Game Launcher\games\", @"\Riot Games\"];
    static readonly string[] NotGames = ["EpicGamesLauncher", "EpicWebHelper", "RiotClientServices"];
    /// <summary>Windows counts shared pictures twice for these. Together they are what the rest does not hold.</summary>
    static readonly HashSet<string> TooHigh = new(StringComparer.OrdinalIgnoreCase) { "dwm", "explorer", "csrss" };
    static readonly Dictionary<string, string> Parts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TextInputHost"] = "Touch keyboard", ["SearchHost"] = "Search", ["StartMenuExperienceHost"] = "Start menu", ["ShellExperienceHost"] = "Notifications", ["LockApp"] = "Lock screen", ["NVIDIA services"] = "NVIDIA services"
    };
    const string OwnExe = "GraphicsMemory", Desktop = "Desktop and taskbar", Graphics = "Graphics system";

    /// <param name="usedMB">Whole card. The Windows part is what the apps do not hold, because Windows' own counter for the desktop is too high.</param>
    public static Grouped Group(double usedMB, IReadOnlyDictionary<int, double> byPid, IReadOnlyDictionary<int, Facts> facts, IReadOnlyList<Native.AppWindow> windows, IReadOnlyDictionary<string, Choice> choices, int self = 0)
    {
        var groups = new Dictionary<string, List<(Facts F, double MB, Known? K)>>(StringComparer.OrdinalIgnoreCase);
        var parts = new Dictionary<string, double>(); double system = 0;
        foreach (var (pid, mb) in byPid)
        {
            if (mb < 0.05) continue;
            var f = facts.GetValueOrDefault(pid) ?? new Facts(pid, "?", WindowsPart: true);
            if (pid == 4) { system += mb; continue; }
            var k = Known.Find(f.Exe);
            if (k?.Kind == AppKind.Windows || k is null && f.WindowsPart)
            {
                if (TooHigh.Contains(f.Exe)) continue;
                var name = Parts.GetValueOrDefault(k?.Name ?? f.Exe, "Other parts of Windows"); parts[name] = parts.GetValueOrDefault(name) + mb; continue;
            }
            var key = pid == self || f.Exe.Equals(OwnExe, StringComparison.OrdinalIgnoreCase) ? "self" : k?.Name ?? f.StoreName ?? Clean(f.Product) ?? Clean(f.Description) ?? f.Exe + ".exe";
            if (!groups.TryGetValue(key, out var l)) groups[key] = l = [];
            l.Add((f, mb, k));
        }
        var withWindow = windows.Select(w => w.Pid).ToHashSet(); var full = windows.Where(w => w.FillsScreen).Select(w => w.Pid).ToHashSet();
        var apps = groups.Select(g => Make(g.Key, g.Value, withWindow, full, choices.GetValueOrDefault(g.Key))).OrderByDescending(a => a.MB).ToList();
        var win = Math.Max(0, usedMB - apps.Sum(a => a.MB));
        if (system > 0) parts[Graphics] = system;
        var desk = win - parts.Values.Sum(); if (desk > 0) parts[Desktop] = desk;
        return new(apps, [.. parts.OrderByDescending(p => p.Value).Select(p => (p.Key, p.Value))], win, system);
    }

    static AppUse Make(string key, List<(Facts F, double MB, Known? K)> l, HashSet<int> withWindow, HashSet<int> full, Choice choice)
    {
        var top = l.MaxBy(x => x.MB); var k = top.K ?? l.Select(x => x.K).FirstOrDefault(x => x is not null); var f = top.F; var mb = l.Sum(x => x.MB);
        var ids = l.Select(x => new Native.ProcessId(x.F.Pid, x.F.Started)).ToList();
        var a = new AppUse { Key = key, Name = key, Kind = AppKind.App, MB = mb, Path = f.Path, Processes = ids, Choice = choice };
        if (key == "self") return a with { Name = "Graphics Memory", Kind = AppKind.Self, Note = "This app" };
        if (k is not null)
        {
            a = a with { Name = k.Name, Kind = k.Kind, Note = k.Note, Action = k.Action, Opens = k.Opens, Selected = k.Selected, Movable = k.Movable };
            return l.Any(x => x.F.Elevated == true) && k.Action == AppAction.Close ? Admin(a) : a;
        }
        var game = choice == Choice.Game || choice == Choice.Ask && !NotGames.Contains(f.Exe, StringComparer.OrdinalIgnoreCase) && (l.Any(x => full.Contains(x.F.Pid)) || GameFolders.Any(g => f.Path?.Contains(g, StringComparison.OrdinalIgnoreCase) == true));
        if (game) return a with { Kind = AppKind.Game, AskChoice = choice == Choice.Game };
        var window = l.Any(x => withWindow.Contains(x.F.Pid));
        var maker = Clean(f.Company) ?? "Unknown publisher";
        a = a with { AskChoice = true, Note = window ? maker : maker + " \u00b7 Background app", Action = choice == Choice.Never ? AppAction.None : window ? AppAction.Close : AppAction.End, Selected = choice == Choice.Always };
        return l.Any(x => x.F.Elevated == true) ? Admin(a) : a;
    }
    static AppUse Admin(AppUse a) => a with { Action = AppAction.None, Selected = false, Note = "Runs as administrator. Close it from its own window." };
    static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Replace("\0", "").Replace("(R)", "").Replace("(TM)", "").Replace("\u00ae", "").Replace("\u2122", "") is { } c && System.Text.RegularExpressions.Regex.Replace(c, @"[(<\[]?\S+@\S+", "").Trim() is { Length: > 0 } t ? t.Length > 60 ? t[..60].Trim() : t : null;
}

/// <summary>Looks up names of running processes, once per process.</summary>
public sealed class ProcessLookup(Func<string, (string Name, bool WindowsPart)?>? store = null)
{
    static readonly string WinDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
    readonly Dictionary<int, Facts> _seen = [];
    public IReadOnlyDictionary<int, Facts> Look(IEnumerable<int> pids)
    {
        var r = new Dictionary<int, Facts>();
        foreach (var pid in pids)
        {
            if (pid == 4) { r[4] = new(4, "System", WindowsPart: true); continue; }
            var d = Native.Describe(pid);
            if (_seen.TryGetValue(pid, out var f) && f.Started == d.Started && d.Started != 0) { r[pid] = f; continue; }
            r[pid] = _seen[pid] = Read(pid, d);
        }
        foreach (var old in _seen.Keys.Except(r.Keys).ToList()) _seen.Remove(old);
        return r;
    }
    Facts Read(int pid, (string? Path, long Started, string? Package, bool? Elevated) d)
    {
        if (d.Path is null) { string n; try { using var p = Process.GetProcessById(pid); n = p.ProcessName; } catch (Exception) { n = "?"; } return new(pid, n, WindowsPart: true, Started: d.Started); }
        var exe = System.IO.Path.GetFileNameWithoutExtension(d.Path); FileVersionInfo? v = null;
        try { v = FileVersionInfo.GetVersionInfo(d.Path); } catch (Exception) { }
        var pkg = d.Package is { } full ? store?.Invoke(full) : null;
        return new(pid, exe, d.Path, v?.FileDescription, v?.ProductName, v?.CompanyName, pkg?.Name, d.Path.StartsWith(WinDir, StringComparison.OrdinalIgnoreCase) || pkg?.WindowsPart == true, d.Elevated, d.Started);
    }
}

public enum CloseOutcome { Closed, StillOpen }
public static class Closer
{
    /// <summary>Asks every window of the app to close and waits. Never ends anything.</summary>
    public static async Task<CloseOutcome> AskAsync(AppUse app, TimeSpan wait)
    {
        var pids = app.Processes.Where(Native.StillThere).Select(p => p.Pid).ToHashSet();
        var mine = Native.Windows().Where(w => pids.Contains(w.Pid)).ToList();
        foreach (var w in mine) Native.AskToClose(w.Handle);
        var end = DateTime.UtcNow + wait;
        do { if (!app.Processes.Any(Native.StillThere)) return CloseOutcome.Closed; await Task.Delay(200).ConfigureAwait(false); } while (DateTime.UtcNow < end && mine.Count > 0);
        return CloseOutcome.StillOpen;
    }
    /// <summary>Ends the app. Only after the user confirmed it for this app.</summary>
    public static async Task<bool> EndAsync(AppUse app)
    {
        foreach (var p in app.Processes) Native.End(p);
        for (var i = 0; i < 15; i++) { if (!app.Processes.Any(Native.StillThere)) return true; await Task.Delay(200).ConfigureAwait(false); }
        return false;
    }
}
