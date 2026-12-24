using System.ComponentModel;
using System.Diagnostics;
using GraphicsMemory.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace GraphicsMemory.App;

/// <summary>Everything a button can do, with its questions. In an example, only the questions are shown.</summary>
static class Actions
{
    static AppState State => AppState.Current;
    static bool _open;

    // ---- dialogs
    static async Task<bool> Ask(string title, object body, string yes, string? no = "Cancel", bool risky = false)
    {
        if (_open) return false; _open = true;
        try
        {
            var d = new ContentDialog { XamlRoot = App.Window.Content.XamlRoot, RequestedTheme = ((FrameworkElement)App.Window.Content).ActualTheme, Title = title, Content = body is string s ? Paragraphs(s) : body, PrimaryButtonText = no is null ? "" : yes, CloseButtonText = no ?? yes, DefaultButton = no is null || risky ? ContentDialogButton.Close : ContentDialogButton.Primary };
            return await d.ShowAsync() == ContentDialogResult.Primary;
        }
        finally { _open = false; }
    }
    static Task Tell(string title, string body) => Ask(title, body, "Done", null);
    static StackPanel Paragraphs(params string[] parts)
    {
        var p = new StackPanel { Spacing = 12, MinWidth = 320 };
        foreach (var t in parts.SelectMany(x => x.Split("\n\n"))) p.Children.Add(new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap });
        return p;
    }
    static async Task<T> Busy<T>(string title, string body, Func<Task<T>> work)
    {
        var p = Paragraphs(body); p.Children.Add(new ProgressBar { IsIndeterminate = true });
        var d = new ContentDialog { XamlRoot = App.Window.Content.XamlRoot, RequestedTheme = ((FrameworkElement)App.Window.Content).ActualTheme, Title = title, Content = p };
        var done = false; d.Closing += (_, e) => e.Cancel = !done;
        _open = true; var shown = d.ShowAsync();
        try { return await work(); } finally { done = true; d.Hide(); try { await shown; } catch (Exception) { } _open = false; }
    }
    static Grid Pair(string left, string right, string? hint = null)
    {
        var g = new Grid { ColumnSpacing = 16, ColumnDefinitions = { new(), new() { Width = GridLength.Auto } } };
        var l = new StackPanel(); l.Children.Add(new TextBlock { Text = left, TextWrapping = TextWrapping.Wrap });
        if (hint is not null) l.Children.Add(new TextBlock { Text = hint, Style = (Style)Application.Current.Resources["Sub"] });
        var r = new TextBlock { Text = right }; Grid.SetColumn(r, 1); g.Children.Add(l); g.Children.Add(r); return g;
    }

    // ---- closing apps
    public static async Task CloseTicked()
    {
        if (State.Figures is not { Ticked.Count: > 0 } f) return;
        var list = f.Ticked.ToList(); var p = new StackPanel { Spacing = 8, MinWidth = 340 };
        foreach (var a in list) p.Children.Add(Pair(a.Name, Text.MB(a.MB), a.Action == AppAction.OpenOther ? $"Opens {a.Opens}" : null));
        p.Children.Add(new TextBlock { Text = "Save your work before you continue.", Margin = new(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap });
        if (await Ask($"Close {(list.Count == 1 ? list[0].Name : list.Count + " apps")}?", p, list.Count == 1 ? "Close app" : "Close apps")) await Close(list);
    }
    public static async Task Run(AppUse a)
    {
        if (a.Action == AppAction.OpenOther) { OpenOther(a); return; }
        if (a.Action == AppAction.End) { if (await AskEnd(a, true)) await Close([a], ended: true); return; }
        if (a.Action == AppAction.Close) await Close([a]);
    }
    static Task<bool> AskEnd(AppUse a, bool background) => background
        ? Ask($"End {a.Name}?", "This app runs in the background and stops right away. Unsaved work is lost.", "End app", risky: true)
        : Ask($"{a.Name} didn\u2019t close", "Check it for unsaved work. If you end it now, unsaved work is lost.", "End app", "Keep open", true);

    static async Task Close(IReadOnlyList<AppUse> list, bool ended = false)
    {
        if (State.IsExample) { await Tell($"{Text.MB(list.Sum(a => a.MB))} freed", "This is an example. No app was closed."); return; }
        var before = State.Snapshot?.Used ?? 0; var closed = new List<AppUse>(); var open = new List<(AppUse App, bool Background)>();
        var windows = Native.Windows().Select(w => w.Pid).ToHashSet();
        foreach (var a in list.Where(a => a.Action == AppAction.OpenOther)) OpenOther(a);
        var ask = list.Where(a => a.Action is AppAction.Close or AppAction.End).ToList();
        if (ended) { if (await Closer.EndAsync(ask[0])) closed.Add(ask[0]); else { await Tell($"{ask[0].Name} is still open", "Windows didn\u2019t allow it to be ended. Close it from its own window."); return; } }
        else
        {
            var background = ask.Where(a => !a.Processes.Any(p => windows.Contains(p.Pid))).ToList(); var normal = ask.Except(background).ToList();
            if (normal.Count > 0)
            {
                var r = await Busy("Closing apps", normal.Count == 1 ? $"Waiting for {normal[0].Name} to close." : "Waiting for your apps to close.", () => Task.WhenAll(normal.Select(a => Closer.AskAsync(a, TimeSpan.FromSeconds(6)))));
                for (var i = 0; i < normal.Count; i++) if (r[i] == CloseOutcome.Closed) closed.Add(normal[i]); else open.Add((normal[i], false));
            }
            open.AddRange(background.Select(a => (a, true)));
            foreach (var (a, bg) in open)
            {
                if (!await AskEnd(a, bg)) continue;
                if (await Closer.EndAsync(a)) closed.Add(a); else await Tell($"{a.Name} is still open", "Windows didn\u2019t allow it to be ended. Close it from its own window.");
            }
        }
        if (closed.Count == 0) { await State.RefreshAsync(); return; }
        await Task.Delay(2000); await State.RefreshAsync();
        var back = closed.Where(c => State.Snapshot?.Groups.Apps.Any(a => a.Key == c.Key) == true).Select(c => c.Name).ToList();
        var freed = before - (State.Snapshot?.Used ?? before);
        var text = State.Figures is { } f ? $"{Text.MB(f.Space.Now)} is now available for games." : "";
        if (back.Count > 0) text = $"{Text.List(back)} started again.\n\n{text}";
        await Tell(freed >= 1 ? $"{Text.MB(freed)} freed" : "No memory freed", text);
    }

    static void OpenOther(AppUse a)
    {
        if (State.IsExample) return;
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string? exe = a.Opens switch { "NVIDIA App" => pf + @"\NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe", "AMD Software" => pf + @"\AMD\CNext\CNext\RadeonSoftware.exe", "Intel Graphics Software" => pf + @"\Intel\Intel Graphics Software\IntelGraphicsSoftware.exe", _ => null };
        if (a.Opens == "Settings") Open("ms-settings:gaming-gamebar"); else if (File.Exists(exe)) Open(exe); else _ = Tell($"Couldn\u2019t open {a.Opens}", $"Open {a.Opens} yourself and turn the overlay off there.");
    }
    public static void OpenHagsSettings() => Open("ms-settings:display-advancedgraphics");
    public static void OpenSystemRestore() => Open(Path.Combine(Environment.SystemDirectory, "rstrui.exe"));
    static void Open(string what) { if (State.IsExample) return; try { Process.Start(new ProcessStartInfo(what) { UseShellExecute = true })?.Dispose(); } catch (Win32Exception) { } }

    // ---- Intel GPU
    public static bool CanMove(AppUse a) => a.Movable && State.Snapshot?.Second is { IsIntel: true } && (State.IsExample || a.Path is { } p && File.Exists(p) && GpuChoice.Read(p) != 1);
    public static async Task Move(AppUse a, bool ask = true)
    {
        if (ask && !await Ask($"Run {a.Name} on the Intel GPU?", $"Frees up to {Text.MB(a.MB)} for games. Restart {a.Name} to apply.", "Use Intel GPU")) return;
        if (State.IsExample || a.Path is not { } p) return;
        try
        {
            State.Settings.Moves.RemoveAll(m => m.Path.Equals(p, StringComparison.OrdinalIgnoreCase));
            State.Settings.Moves.Insert(0, new(a.Name, p, GpuChoice.Read(p), DateTime.Now)); State.Settings.Save(); GpuChoice.Write(p, 1);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Log.Write(e); await Tell("Couldn\u2019t save this setting", "Nothing has changed. Try again."); }
        await State.RefreshAsync();
    }
    public static async Task MoveBack(GpuMove m)
    {
        if (!await Ask("Undo this change?", $"{m.Name} uses its previous graphics card again after you restart it.", "Undo")) return;
        try { GpuChoice.Write(m.Path, m.Before); State.Settings.Moves.Remove(m); State.Settings.Save(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Log.Write(e); await Tell("Couldn\u2019t undo this change", "Nothing has changed. Try again."); }
        await State.RefreshAsync();
    }

    // ---- reserved memory
    public const string LowTitle = "Below the recommended amount";
    public static string LowText(double total) => $"Keep at least {Text.MB(Limits.WarnBelow(total))}. With less, Windows and your game compete for the same memory, which can cause stutter.";
    /// <summary>Asks, then changes both values. Any allowed pair, on any card; below the recommended amount it warns.</summary>
    public static async Task Release(IReadOnlyList<AppUse>? moves = null, Pair? pick = null)
    {
        if (State.Figures is not { } f) return; moves ??= [];
        if (pick is null && !f.Offer) { foreach (var m in moves) await Move(m, moves.Count == 1); return; }
        var to = pick ?? f.Advice.Best; var limit = Limits.LimitMB(f.Total, to); var more = limit - f.Limit; var low = Limits.IsLow(f.Total, to); var def = to == Limits.Default;
        var body = Paragraphs(more == 0 ? $"Each game can use up to {Text.MB(limit)}, the same as now." : $"Each game can use up to {Text.MB(limit)} instead of {Text.MB(f.Limit)}.");
        if (low) body.Children.Add(new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Warning, Title = LowTitle, Message = LowText(f.Total), MaxWidth = 460 });
        body.Children.Add(new TextBlock { Text = "A restore point and a backup are created first, so you can undo this at any time. Windows asks for admin permission, and the change takes effect after a restart.", TextWrapping = TextWrapping.Wrap });
        if (moves.Count > 0) body.Children.Add(new TextBlock { Text = $"{Text.List([.. moves.Select(m => m.Name)])} will run on the Intel GPU after you restart {(moves.Count == 1 ? "it" : "them")}.", TextWrapping = TextWrapping.Wrap });
        var v = f.S.Values; string Then(int n) => def ? "not set" : $"{n}";
        body.Children.Add(new Expander { Header = "Show details", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Content = new TextBlock { Style = (Style)Application.Current.Resources["Sub"], IsTextSelectionEnabled = true, Text = $"Windows registry, GraphicsDrivers\\MemoryManager\n{LimitNames.Frag}: {Show(v.Frag)} \u2192 {Then(to.Frag)}\n{LimitNames.Cap}: {Show(v.Cap)} \u2192 {Then(to.Cap)}" } });
        var (title, yes) = more > 0 ? ($"Release {Text.MB(more)}?", "Release") : more < 0 ? ($"Reserve {Text.MB(-more)} more?", "Reserve") : ("Change reserved memory?", "Change");
        if (!await Ask(title, body, low ? yes + " anyway" : yes, risky: low)) return;
        foreach (var m in moves) await Move(m, false);
        await Change(def ? new(ChangeKind.Default) : new(ChangeKind.Raise, to));
        static string Show(StoredValue s) => !s.Exists ? "not set" : s.Data ?? "";
    }
    public static async Task Undo(ChangeRecord r)
    {
        if (State.Figures is not { } f) return;
        if (await Ask("Undo this change?", $"Windows reserves {Text.MB(f.Total - Limits.LimitMB(f.Total, r.Before.Effective))} again after a restart.", "Undo")) await Change(new(ChangeKind.Undo, null, r.Id));
    }
    public static async Task Reset()
    {
        if (State.Figures is not { } f) return;
        if (await Ask("Reset to Windows default?", $"Windows reserves {Text.MB(f.Total - f.Default)} again after a restart. Your current settings are backed up first.", "Reset")) await Change(new(ChangeKind.Default));
    }

    static async Task Change(HelperRequest q)
    {
        if (State.IsExample) { await Tell("Restart to finish", "This is an example. Nothing was changed."); return; }
        var r = await Busy("Changing the setting", "Creating a restore point and a backup. This can take a few minutes.", () => RunHelper(q));
        if (r is HelperResult.NoRestorePointToday or HelperResult.RestoreOff or HelperResult.RestoreFailed)
        {
            var why = r switch { HelperResult.NoRestorePointToday => "Windows creates only one every 24 hours.", HelperResult.RestoreOff => "System Protection is turned off for this PC.", _ => "Windows didn\u2019t create it." };
            if (!await Ask("Couldn\u2019t create a restore point", $"{why} Nothing has changed yet.\n\nYour current settings are backed up, so you can still undo this change.", "Continue")) { await State.RefreshAsync(); return; }
            r = await Busy("Changing the setting", "Creating a backup.", () => RunHelper(q with { SkipRestorePoint = true }));
        }
        State.LoadHistory(); await State.RefreshAsync();
        switch (r)
        {
            case HelperResult.Done: await Finished(); break;
            case null: await Tell("Nothing has changed", "Admin permission is needed to change this setting."); break;
            case HelperResult.WriteFailedUndone: await Tell("Couldn\u2019t change the setting", "Your previous settings were put back."); break;
            case HelperResult.WriteFailed: await Tell("Couldn\u2019t finish the change", "Open History and select Reset."); break;
            case HelperResult.FolderNotSafe: await Tell("Couldn\u2019t save a backup", $"Nothing has changed. Delete the folder {BackupFolder.Default} and try again."); break;
            case HelperResult.BackupFailed: await Tell("Couldn\u2019t save a backup", "Nothing has changed. Check that your PC has free disk space."); break;
            default: await Tell("Couldn\u2019t change the setting", "Check Reserved memory for the current setting, then try again."); break;
        }
    }
    static async Task Finished()
    {
        var made = State.LastChange?.Restore.Outcome == RestoreOutcome.Created;
        if (await Ask("Restart to finish", "Your change takes effect after a restart. " + (made ? "A restore point and a backup were created." : "Your previous settings are backed up."), "Restart now", "Later")) RestartPC();
    }
    public static async Task AskRestart() { if (await Ask("Restart now?", "Save your work before you continue.", "Restart now", "Later")) RestartPC(); }
    static void RestartPC() { if (!State.IsExample) Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/r /t 0") { CreateNoWindow = true, UseShellExecute = false })?.Dispose(); }

    /// <summary>Starts the small admin program. Null when the user said no to Windows' question.</summary>
    static async Task<HelperResult?> RunHelper(HelperRequest q)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "GraphicsMemory.Helper.exe");
        try
        {
            var i = new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" }; foreach (var a in q.ToArgs()) i.ArgumentList.Add(a);
            using var p = Process.Start(i); if (p is null) return HelperResult.Unexpected;
            await p.WaitForExitAsync(); return Enum.IsDefined((HelperResult)p.ExitCode) ? (HelperResult)p.ExitCode : HelperResult.Unexpected;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return null; }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException) { Log.Write(e); return HelperResult.Unexpected; }
    }

    // ---- HAGS
    public static async Task CheckHags()
    {
        var p = Paragraphs("1.  Close your game.\n2.  In Settings, turn off Hardware-accelerated GPU scheduling, then restart.\n3.  Open Graphics Memory to see the result.");
        if (State.Snapshot?.Card?.IsNvidia == true) p.Children.Add(new TextBlock { Text = "NVIDIA frame generation doesn\u2019t work while this is off.", TextWrapping = TextWrapping.Wrap });
        if (await Ask("Check how much memory HAGS uses", p, "Open Settings")) { State.Settings.Save(); OpenHagsSettings(); }
    }

    /// <summary>Opens one of the questions directly, to look at it.</summary>
    public static Task Show(string dialog) => dialog switch { "close" => CloseTicked(), "release" => Release(), "hags" => CheckHags(), "reset" => Reset(), "undo" when State.LastChange is { } l => Undo(l), "end" when State.Figures?.List.FirstOrDefault(a => a.Action == AppAction.End) is { } a => AskEnd(a, true), "still" when State.Figures?.List.FirstOrDefault(a => a.Action == AppAction.Close) is { } a => AskEnd(a, false), _ => Task.CompletedTask };
}
