using GraphicsMemory.App.Pages;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
namespace GraphicsMemory.App;

public sealed partial class MainWindow : Window
{
    readonly DispatcherQueueTimer _timer; readonly Options _options; bool _first = true;
    readonly Windows.UI.ViewManagement.UISettings _ui = new();

    public MainWindow(Options o)
    {
        _options = o; InitializeComponent();
        ExtendsContentIntoTitleBar = true; SetTitleBar(Bar); AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico"));
        if (AppState.Current.ExampleName is { } ex) Bar.Subtitle = $"Example ({ex})";
        Root.RequestedTheme = o.Theme switch { "light" => ElementTheme.Light, "dark" => ElementTheme.Dark, _ => ElementTheme.Default };
        AppWindow.TitleBar.PreferredTheme = o.Theme switch { "light" => TitleBarTheme.Light, "dark" => TitleBarTheme.Dark, _ => TitleBarTheme.UseDefaultAppMode };
        Look(); _ui.AdvancedEffectsEnabledChanged += (_, _) => DispatcherQueue.TryEnqueue(Look);
        Root.Loaded += (_, _) => Size();
        AppState.Current.Changed += Update;
        _timer = DispatcherQueue.CreateTimer(); _timer.Interval = TimeSpan.FromSeconds(2);
        _timer.Tick += (_, _) => { if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized }) return; _ = AppState.Current.RefreshAsync(); };
        _timer.Start(); _ = AppState.Current.RefreshAsync();
        Closed += (_, _) => { _timer.Stop(); AppState.Current.Settings.Save(); };
        if (o.Custom?.Split(',') is [var f, var c] && int.TryParse(f, out var fn) && int.TryParse(c, out var cn)) { ReservedPage.StartCustom = true; ReservedPage.StartPair = new(fn, cn); }
        Go(o.Page);
    }

    /// <summary>The see-through background only when Windows has transparency on. Otherwise plain, like Settings.</summary>
    void Look()
    {
        var on = (_ui.AdvancedEffectsEnabled || Environment.GetEnvironmentVariable("GM_MICA") == "1") && Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported();
        SystemBackdrop = on ? new MicaBackdrop() : null; Plain.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
    }
    void Size()
    {
        var s = Root.XamlRoot.RasterizationScale; var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        if (AppWindow.Presenter is OverlappedPresenter p) { p.PreferredMinimumWidth = (int)(500 * s); p.PreferredMinimumHeight = (int)(480 * s); }
        int w = Math.Min((int)(1120 * s), area.Width - 40), h = Math.Min((int)(980 * s), area.Height - 40);
        AppWindow.MoveAndResize(new(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h));
    }

    public void Go(string page) => Nav.SelectedItem = Nav.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(i => (string)i.Tag == page) ?? Nav.MenuItems[0];
    void Selected(NavigationView v, NavigationViewSelectionChangedEventArgs e)
    {
        if (e.SelectedItem is not NavigationViewItem i) return;
        Pages.Navigate(i.Tag switch { "apps" => typeof(AppsPage), "reserved" => typeof(ReservedPage), "tips" => typeof(TipsPage), "history" => typeof(HistoryPage), "report" => typeof(ReportPage), _ => typeof(HomePage) }, null, e.RecommendedNavigationTransitionInfo ?? new EntranceNavigationTransitionInfo());
    }
    void TogglePane(TitleBar b, object e) => Nav.IsPaneOpen = !Nav.IsPaneOpen;
    void ModeChanged(NavigationView v, NavigationViewDisplayModeChangedEventArgs e) => CardInfo.Visibility = e.DisplayMode == NavigationViewDisplayMode.Expanded ? Visibility.Visible : Visibility.Collapsed;

    void Update()
    {
        var s = AppState.Current; Loading.IsActive = false; Loading.Visibility = Visibility.Collapsed;
        CardName.Text = s.Snapshot?.Card?.ShortName ?? ""; CardSize.Text = s.Snapshot?.Card is { } c ? $"{c.BoxGB} GB graphics memory" : "";
        var ok = s.Figures is not null; Pages.Visibility = ok ? Visibility.Visible : Visibility.Collapsed; Empty.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
        EmptyTitle.Text = s.Snapshot?.Card is null ? "No graphics card found" : "Can\u2019t read graphics memory";
        EmptyText.Text = s.Snapshot?.Card is null ? "This app works with NVIDIA, AMD and Intel graphics cards that have their own memory." : "Windows isn\u2019t reporting any figures. Restart your PC, then try again.";
        if (_first && ok) { _first = false; if (_options.Dialog is { } d) DispatcherQueue.TryEnqueue(async () => { await Task.Delay(600); await Actions.Show(d); }); }
    }
}
