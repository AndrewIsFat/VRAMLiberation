using CommunityToolkit.WinUI.Controls;
using GraphicsMemory.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
namespace GraphicsMemory.App.Pages;

public sealed partial class HistoryPage : StatePage
{
    string _shown = "?";
    public HistoryPage() => InitializeComponent();
    protected override void Show(Figures f)
    {
        var d = $"Reserves {Text.MB(f.Total - f.Default)} again. Requires a restart."; if (ResetCard.Description as string != d) ResetCard.Description = d; ResetButton.IsEnabled = !f.S.Values.IsDefault;
        var key = string.Join('|', State.History.Select(h => h.Id + h.Status)) + "#" + string.Join('|', State.Settings.Moves.Select(m => m.Path)) + "#" + f.S.Values.LastWrite; if (key == _shown) return; _shown = key;
        Items.Children.Clear(); var list = new List<(DateTime Time, SettingsCard Card)>(); long At(LimitState s) => Limits.LimitMB(f.Total, s.Effective);
        var last = State.LastChange;
        foreach (var h in State.History.Where(h => h.Status != ChangeStatus.RolledBack))
        {
            var diff = At(h.After) - At(h.Before);
            var title = h.Status != ChangeStatus.Done ? "Unfinished change" : h.Kind switch { ChangeKind.Raise when diff < 0 => $"Reserved {Text.MB(-diff)} more", ChangeKind.Raise => $"Released {Text.MB(diff)} of reserved memory", ChangeKind.Undo => "Undid the last change", _ => "Reset to Windows default" };
            var restore = h.Restore.Outcome == RestoreOutcome.Created ? "Restore point created" : "Backed up without a restore point";
            list.Add((h.Time, Card("\uE9F5", title, $"{Text.When(h.Time)} \u00b7 {restore}", h == last ? async () => await Actions.Undo(h) : null)));
        }
        if (!f.S.Values.IsDefault && f.S.Values.LastWrite is { } w && (last is null || !last.After.SameValues(f.S.Values)))
            list.Add((w, Card("\uE9F5", At(f.S.Values) > f.Default ? $"Released {Text.MB(At(f.S.Values) - f.Default)} of reserved memory" : "Changed reserved memory", $"{Text.When(w)} \u00b7 Changed outside this app", null)));
        foreach (var m in State.Settings.Moves) list.Add((m.Time, Card("\uE7F8", $"Moved {m.Name} to the Intel GPU", $"{Text.When(m.Time)} \u00b7 Restart the app to apply", async () => await Actions.MoveBack(m))));
        foreach (var x in list.OrderByDescending(x => x.Time)) Items.Children.Add(x.Card); None.IsOpen = list.Count == 0;
    }
    static SettingsCard Card(string glyph, string title, string note, Action? undo)
    {
        var c = new SettingsCard { Header = title, Description = note, HeaderIcon = new FontIcon { Glyph = glyph } };
        if (undo is not null) { var b = new Button { Content = "Undo" }; AutomationProperties.SetName(b, "Undo: " + title); b.Click += (_, _) => undo(); c.Content = b; }
        return c;
    }
    async void Reset(object s, RoutedEventArgs e) => await Actions.Reset();
    void OpenRestore(object s, RoutedEventArgs e) => Actions.OpenSystemRestore();
}
