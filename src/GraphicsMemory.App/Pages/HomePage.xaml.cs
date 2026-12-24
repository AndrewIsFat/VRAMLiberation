using System.Collections.ObjectModel;
using GraphicsMemory.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
namespace GraphicsMemory.App.Pages;

public sealed partial class HomePage : StatePage
{
    readonly ObservableCollection<AppRow> _rows = [];
    public HomePage() { InitializeComponent(); Ticks.ItemsSource = _rows; }

    protected override void Show(Figures f)
    {
        RoomTitle.Text = f.Game > 0 ? "Available for your game" : "Available for games"; Room.Text = Text.MB(f.Space.Now); InUse.Text = $"{Text.MB(f.Used)} of {Text.MB(f.Total)} in use";
        Bar.Show(f); AppRow.Sync(_rows, f.List); Say(f);
        CloseButton.Content = f.Ticked.Count switch { 0 => "Close apps", 1 => "Close app", var n => $"Close {n} apps" }; CloseButton.IsEnabled = f.Ticked.Count > 0; CloseButton.Visibility = If(f.List.Count > 0);
        ReserveText.Text = Text.Reserve(f); ReleaseButton.Content = f.Offer ? "Release" : "Change"; AutomationProperties.SetName(ReleaseButton, f.Offer ? "Release reserved memory" : "Change reserved memory"); HagsText.Text = Text.Hags(f); HagsButton.Visibility = If(Text.HagsCheck(f));
        Step1.Text = Text.MB(f.Space.Now); Step2.Text = Text.MB(f.Space.AfterClose); Step3.Text = Text.MB(f.Space.AfterRelease);
        var third = f.Offer || f.Pending && f.Expected > f.Limit; Step3Box.Visibility = If(third); Steps.Margin = new(0, 0, third ? 0 : -8, 0); Third.Width = third ? new(1, GridUnitType.Star) : new(0); Step3Title.Text = f.Pending ? "After a restart" : "After releasing reserved memory";
        Status(f);
    }

    void Say(Figures f)
    {
        Sentence.Inlines.Clear();
        void Add(string t, bool bold = false) => Sentence.Inlines.Add(new Run { Text = t, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal });
        if (f.List.Count == 0) { Add("No open apps are using graphics memory."); return; }
        if (f.Ticked.Count == 0) { Add("Select the apps you want to close."); return; }
        Add("Close "); Add(Text.List([.. f.Ticked.Select(a => a.Name)]), true); Add(" to free up to "); Add(Text.MB(f.Selected), true); Add(".");
        var extra = f.Space.AfterClose - f.Space.Now; if (extra >= f.Selected - 1) return;
        if (extra >= 1) Add($" Games can use {Text.MB(extra)} of it.");
        if (f.Offer) Add(extra >= 1 ? " Release reserved memory to use the rest." : " Release reserved memory so games can use it."); else if (f.Pending && f.Expected > f.Limit) Add(" Restart your PC so games can use it."); else if (extra < 1 && f.Check != CheckState.NoEffect) Add(" Games already have the most they can use.");
    }

    void Status(Figures f)
    {
        var id = State.LastChange?.Id ?? f.S.Values.LastWrite?.ToString("s");
        var (open, kind, title, text) = f.Check switch
        {
            CheckState.RestartNeeded => (true, InfoBarSeverity.Warning, "Restart to finish", $"The limit per game changes from {Text.MB(f.Limit)} to {Text.MB(f.Expected)} after a restart."),
            CheckState.NoEffect => (true, InfoBarSeverity.Warning, "Your change didn\u2019t take effect", $"The limit is still {Text.MB(f.Limit)}. Restart your PC to try again, or undo the change in History."),
            CheckState.Worked when State.LastChange is not null => (true, InfoBarSeverity.Success, "Your change worked", $"Each game can now use up to {Text.MB(f.Limit)}."),
            _ => (false, InfoBarSeverity.Informational, "", "")
        };
        if (kind == InfoBarSeverity.Success && State.Settings.SeenCheck == id) open = false;
        Info.Severity = kind; Info.Title = title; Info.Message = text; Info.IsClosable = kind == InfoBarSeverity.Success; InfoButton.Visibility = If(f.Check == CheckState.RestartNeeded); if (Info.IsOpen != open) Info.IsOpen = open;
    }
    void CloseInfo(InfoBar b, object e) { State.Settings.SeenCheck = State.LastChange?.Id; State.Settings.Save(); }

    void Tick(object s, RoutedEventArgs e) { var b = (CheckBox)s; if (b.DataContext is AppRow r) State.Tick(r.Use.Key, b.IsChecked == true); }
    async void CloseApps(object s, RoutedEventArgs e) => await Actions.CloseTicked();
    async void Release(object s, RoutedEventArgs e)
    {
        if (State.Figures is { Offer: true }) { await Actions.Release(); return; }
        ReservedPage.StartCustom = true; App.Window.Go("reserved");
    }
    async void CheckHags(object s, RoutedEventArgs e) => await Actions.CheckHags();
    async void RestartNow(object s, RoutedEventArgs e) => await Actions.AskRestart();
}
