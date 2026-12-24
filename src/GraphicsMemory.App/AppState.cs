using GraphicsMemory.Core;
namespace GraphicsMemory.App;

/// <summary>All figures for the pages, worked out from one reading.</summary>
public sealed record Figures(Snapshot S, Adapter Card, double Total, double Windows, double? HagsMB, double Game, double Overlays, double Apps, double Used, double Free, long Default, long Limit, Advice Advice, bool Offer, CheckState Check, IReadOnlyList<AppUse> List, IReadOnlyList<AppUse> Ticked, double Selected, Space Space)
{
    public long Expected => Limits.LimitMB(Total, S.Values.Effective);
    public bool Raised => Limit > Default + RestartCheck.Margin;
    /// <summary>The values set now keep less than recommended.</summary>
    public bool Low => Limits.IsLow(Total, S.Values.Effective);
    public bool CanRecommend => (Offer || Low) && Advice.Best != S.Values.Effective;
    public long Recommended => Offer || Low ? Advice.BestLimit : Pending ? Expected : Check == CheckState.NoEffect ? Expected : Limit;
    public bool Pending => Check == CheckState.RestartNeeded;
}

public sealed class AppState
{
    public static AppState Current { get; private set; } = null!;
    public static void Start(Options o) => Current = new AppState(o);

    readonly IReader _reader; readonly Example? _example; readonly Steady _windows = new(); readonly Dictionary<string, bool> _ticks = new(StringComparer.OrdinalIgnoreCase); bool _busy; int _reads;
    public Settings Settings { get; }
    public BackupFolder Backups { get; } = new(BackupFolder.Default);
    public IReadOnlyList<ChangeRecord> History { get; private set; } = [];
    public Snapshot? Snapshot { get; private set; }
    public Figures? Figures { get; private set; }
    public string? ExampleName => _example?.Title;
    public bool IsExample => _example is not null;
    public DateTime Boot { get; } = DateTime.Now - TimeSpan.FromMilliseconds(Environment.TickCount64);
    public event Action? Changed;

    AppState(Options o)
    {
        _example = o.Example is { } n ? Example.Find(n) : null;
        _reader = _example is not null ? _example : new LiveReader();
        Settings = _example is not null ? new Settings { ReadOnly = true, Hags = _example.Hags } : Settings.Load();
        LoadHistory();
    }

    public void LoadHistory() => History = _example?.History ?? Backups.All();
    public ChangeRecord? LastChange => History.FirstOrDefault(h => h.Status == ChangeStatus.Done);

    public async Task RefreshAsync()
    {
        if (_busy) return; _busy = true;
        try
        {
            var choices = new Dictionary<string, Choice>(Settings.Choices, StringComparer.OrdinalIgnoreCase);
            Snapshot = await Task.Run(() => _reader.Read(choices)); Work(true); Changed?.Invoke();
        }
        catch (Exception e) { Log.Write(e); }
        finally { _busy = false; }
    }

    public bool IsTicked(AppUse a) => _ticks.TryGetValue(a.Key, out var t) ? t : a.Selected;
    public void Tick(string key, bool on) { _ticks[key] = on; Work(false); Changed?.Invoke(); }
    public void Choose(string key, Choice c) { if (c == Choice.Ask) Settings.Choices.Remove(key); else Settings.Choices[key] = c; _ticks.Remove(key); Settings.Save(); _ = RefreshAsync(); }

    void Work(bool fresh)
    {
        if (Snapshot is not { Card: { } card, ReadOk: true } s) { Figures = null; return; }
        var g = s.Groups; double total = card.MemoryMB, game = g.Sum(AppKind.Game);
        if (fresh)
        {
            if (game == 0) _windows.Add(g.WindowsMB);
            var (on, off) = (Settings.Hags.OnMB, Settings.Hags.OffMB); Settings.Hags.Learn(s.Hags, g.SystemMB, game > 0);
            if (++_reads % 60 == 1 && (on != Settings.Hags.OnMB || off != Settings.Hags.OffMB)) Settings.Save();
        }
        var def = Limits.LimitMB(total, Limits.Default); var effective = s.Values.Effective; var expected = Limits.LimitMB(total, effective);
        var advice = Limits.Advise(total, _windows.Value ?? g.WindowsMB, effective);
        var changed = LastChange is { } l && (s.Values.LastWrite is not { } w || l.Time >= w.AddMinutes(-15)) ? l.Time : s.Values.LastWrite;
        var previous = LastChange is { } last && changed == last.Time ? Limits.LimitMB(total, last.Before.Effective) : def;
        var check = _example?.Check ?? RestartCheck.Compare(changed, Boot, expected, card.LimitMB is null ? null : s.Limit, previous);
        var hags = s.Hags == Hags.On && Settings.Hags.UsesMB is { } u && u >= 1 ? Math.Min(u, g.WindowsMB) : (double?)null;
        var list = g.Apps.Where(a => a.Kind is AppKind.App or AppKind.Overlay && a.Action != AppAction.None && a.MB >= 1).ToList();
        var ticked = list.Where(IsTicked).ToList(); var sel = ticked.Sum(a => a.MB);
        var offer = advice.CanRaise && check != CheckState.RestartNeeded;
        var best = offer ? advice.BestLimit : check == CheckState.RestartNeeded ? expected : s.Limit;
        Figures = new(s, card, total, g.WindowsMB - (hags ?? 0), hags, game, g.Sum(AppKind.Overlay), g.Sum(AppKind.App) + g.Sum(AppKind.Self), s.Used, Math.Max(0, total - s.Used), def, s.Limit, advice, offer, check, list, ticked, sel, Space.Of(total, s.Used, game, s.Limit, best, sel));
    }
}

/// <summary>Made-up situations to look at the screens with. Nothing is read or changed.</summary>
public sealed class Example : IReader
{
    public required string Title { get; init; }
    public required Snapshot Data { get; init; }
    public CheckState? Check { get; init; }
    public HagsUsage Hags { get; init; } = new();
    public IReadOnlyList<ChangeRecord> History { get; init; } = [];
    public Snapshot Read(IReadOnlyDictionary<string, Choice> c) => Data;
    public void Dispose() { }

    static AppUse A(string name, double mb, AppKind kind = AppKind.App, string note = "", AppAction act = AppAction.Close, bool on = true, bool ask = false, string? opens = null, bool move = false) => new() { Key = name, Name = name, MB = mb, Kind = kind, Note = note, Action = act, Selected = on, AskChoice = ask, Opens = opens, Movable = move };
    static readonly AppUse Nv = A("NVIDIA overlay", 150, AppKind.Overlay, "Turn off in NVIDIA App", AppAction.OpenOther, opens: "NVIDIA App"), Chrome = A("Chrome", 320, note: "Web browser", move: true), Discord = A("Discord", 60, note: "Closing it ends voice chats", on: false);
    static readonly LimitState None = LimitState.Untouched, Set = new(true, StoredValue.Dword(4), StoredValue.Dword(2), new(2026, 12, 25, 14, 10, 0));
    static Snapshot Make(uint vendor, string card, double mb, Hags hags, (string, double)[] win, AppUse[] apps, LimitState v, bool raised = false, string? second = null)
    {
        var w = win.Sum(x => x.Item2); var g = new Grouped([.. apps.OrderByDescending(a => a.MB)], win, w, win.LastOrDefault().Item2);
        return new(new(card, vendor, 1, mb, 1, false, null), second is null ? null : new(second, 0x8086, 2, 128, 1, false, null), Limits.LimitMB(mb, raised ? v.Effective : Limits.Default), w + apps.Sum(a => a.MB), hags, g, v, true);
    }
    static readonly (string, double)[] W4 = [("Desktop and taskbar", 155), ("Touch keyboard", 18), ("Search", 16), ("Start menu", 9), ("Notifications", 8), ("Lock screen", 8), ("Graphics system", 4)];
    static (string, double)[] Big(double sys) => [("Desktop and taskbar", 220), ("Start menu", 40), ("Graphics system", sys)];
    static ChangeRecord Rec(ChangeStatus s = ChangeStatus.Done) => new() { Id = "20261225-141000", Time = new(2026, 12, 25, 14, 10, 0), Kind = ChangeKind.Raise, Before = None, After = Set, Restore = new(RestoreOutcome.Created, 7), Status = s };
    const string Rtx = "NVIDIA GeForce RTX Laptop GPU", Uhd = "Intel(R) UHD Graphics";

    public static Example Find(string n)
    {
        AppUse[] four = [A("Firefox", 106, note: "Web browser", move: true), A("Discord", 23, note: "Closing it ends voice chats", on: false), A("Phone Link", 7, note: "Background app")];
        return n switch
        {
            "4gb" => new() { Title = n, Data = Make(0x10DE, Rtx, 3962, Core.Hags.Off, W4, four, None, second: Uhd) },
            "game" => new() { Title = n, Data = Make(0x10DE, Rtx, 3962, Core.Hags.On, W4, [A("Game", 3050, AppKind.Game, act: AppAction.None), .. four, Nv], Set, true, Uhd), Check = CheckState.Nothing },
            "12gb" => new() { Title = n, Data = Make(0x8086, "Intel(R) Arc(TM) Graphics", 12288, Core.Hags.On, Big(154), [A("Intel graphics overlay", 90, AppKind.Overlay, "Turn off in Intel Graphics Software", AppAction.OpenOther, opens: "Intel Graphics Software"), Chrome], None), Hags = new() { OnMB = 154, OffMB = 4 } },
            "16gb" => new() { Title = n, Data = Make(0x1002, "AMD Radeon RX", 16384, Core.Hags.On, Big(250), [A("AMD overlay and Instant Replay", 260, AppKind.Overlay, "Turn off in AMD Software", AppAction.OpenOther, opens: "AMD Software"), Chrome, A("Steam", 70, note: "Some games need Steam to run", on: false)], None) },
            "restart" => new() { Title = n, Data = Make(0x10DE, Rtx, 3962, Core.Hags.Off, W4, four, Set), Check = CheckState.RestartNeeded, History = [Rec()] },
            "worked" => new() { Title = n, Data = Make(0x10DE, Rtx, 3962, Core.Hags.Off, W4, four, Set, true), Check = CheckState.Worked, History = [Rec()] },
            "failed" => new() { Title = n, Data = Make(0x10DE, Rtx, 3962, Core.Hags.Off, W4, four, Set), Check = CheckState.NoEffect, History = [Rec()] },
            "custom" => new() { Title = n, Data = Make(0x10DE, Rtx, 3962, Core.Hags.Off, W4, four, Set with { Frag = StoredValue.Dword(1), Cap = StoredValue.Dword(1) }, true), Check = CheckState.Nothing },
            "nocard" => new() { Title = n, Data = new(null, null, 0, 0, Core.Hags.Unknown, new([], [], 0, 0), None, true) },
            _ => new() { Title = "8gb", Data = Make(0x10DE, "NVIDIA GeForce RTX", 8192, Core.Hags.On, Big(100), [Nv, A("Medal", 210, AppKind.Overlay, "Clips aren\u2019t recorded while it\u2019s closed"), Chrome, Discord, A("Desk Lights", 95, note: "Example Software \u00b7 Background app", act: AppAction.End, on: false, ask: true), A("xhelper.exe", 40, note: "Unknown publisher \u00b7 Background app", act: AppAction.End, on: false, ask: true)], None) }
        };
    }
}
