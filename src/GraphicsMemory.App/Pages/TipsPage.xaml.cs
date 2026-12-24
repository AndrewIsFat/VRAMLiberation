using Microsoft.UI.Xaml;
namespace GraphicsMemory.App.Pages;

public sealed partial class TipsPage : StatePage
{
    public TipsPage() => InitializeComponent();
    protected override void Show(Figures f)
    {
        var maker = f.Card.IsNvidia ? "NVIDIA" : f.Card.IsAmd ? "AMD" : "Intel"; Screen.Visibility = If(f.Card.Screens > 0);
        Set(Screen, $"Your monitor is connected to the {maker} card", $"Windows uses {Text.MB(f.Windows + (f.HagsMB ?? 0))} to show your desktop.");
        Set(Hags, "GPU scheduling (HAGS)", f.Card.IsNvidia ? "NVIDIA frame generation only works when this is on." : "Uses graphics memory when it\u2019s on.");
    }
    static void Set(CommunityToolkit.WinUI.Controls.SettingsCard c, string h, string d) { if (c.Header as string != h) c.Header = h; if (c.Description as string != d) c.Description = d; }
    void OpenSettings(object s, RoutedEventArgs e) => Actions.OpenHagsSettings();
    void ShowApps(object s, RoutedEventArgs e) => App.Window.Go("apps");
}
