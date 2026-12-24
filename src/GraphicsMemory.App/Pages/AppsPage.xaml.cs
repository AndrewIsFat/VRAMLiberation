using System.Collections.ObjectModel;
using GraphicsMemory.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
namespace GraphicsMemory.App.Pages;

public sealed partial class AppsPage : StatePage
{
    readonly ObservableCollection<AppRow> _games = [], _overlays = [], _apps = [];
    public AppsPage() { InitializeComponent(); Games.ItemsSource = _games; Overlays.ItemsSource = _overlays; Others.ItemsSource = _apps; }

    protected override void Show(Figures f)
    {
        var all = f.S.Groups.Apps.Where(a => a.MB >= 1 || a.Choice != Choice.Ask).ToList(); Bar.Show(f);
        AppRow.Sync(_games, [.. all.Where(a => a.Kind == AppKind.Game)]); AppRow.Sync(_overlays, [.. all.Where(a => a.Kind == AppKind.Overlay)]); AppRow.Sync(_apps, [.. all.Where(a => a.Kind is AppKind.App or AppKind.Self)]);
        GamePart.Visibility = If(_games.Count > 0); NoOverlays.Visibility = If(_overlays.Count == 0); NoApps.Visibility = If(_apps.Count == 0);
        WindowsSize.Text = Text.MB(f.Windows + (f.HagsMB ?? 0)); var parts = string.Join(" \u00b7 ", f.S.Groups.WindowsParts.Where(p => p.MB >= 1).Select(p => $"{p.Name} {Text.N(p.MB)}"));
        if (WindowsCard.Description as string != parts) WindowsCard.Description = parts;
        var h = Text.Hags(f); if (HagsCard.Description as string != h) HagsCard.Description = h; HagsButton.Visibility = If(Text.HagsCheck(f));
    }
    static AppRow? Row(object s) => (s as FrameworkElement)?.DataContext as AppRow;
    async void Act(object s, RoutedEventArgs e) { if (Row(s) is { } r) await Actions.Run(r.Use); }
    async void Move(object s, RoutedEventArgs e) { if (Row(s) is { } r) await Actions.Move(r.Use); }
    void Chosen(object s, SelectionChangedEventArgs e) { if (Row(s) is { } r && ((ComboBox)s).SelectedIndex is >= 0 and var i && i != (int)r.Use.Choice) State.Choose(r.Use.Key, (Choice)i); }
    async void CheckHags(object s, RoutedEventArgs e) => await Actions.CheckHags();
}
