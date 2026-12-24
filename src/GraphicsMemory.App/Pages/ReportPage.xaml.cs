using System.Text;
using GraphicsMemory.Core;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
namespace GraphicsMemory.App.Pages;

public sealed partial class ReportPage : StatePage
{
    public ReportPage() => InitializeComponent();
    protected override void Show(Figures f) { var t = Make(f); if (Body.Text != t && Body.SelectedText.Length == 0) Body.Text = t; }
    static string Make(Figures f)
    {
        var b = new StringBuilder(); void L(string a, string v) => b.Append(a.Length > 30 ? a[..30] : a).Append(' ', Math.Max(1, 32 - a.Length)).Append(v).Append('\n');
        L("Graphics card", $"{f.Card.ShortName}, {f.Card.BoxGB} GB"); L("Memory", Text.MB(f.Total)); L("In use", Text.MB(f.Used)); L("Limit per game", Text.MB(f.Limit)); L("Recommended limit", Text.MB(f.Recommended));
        L("GPU scheduling", f.S.Hags == Hags.On ? "On" : f.S.Hags == Hags.Off ? "Off" : "Not available"); L("Windows build", Environment.OSVersion.Version.Build.ToString()); b.Append('\n');
        L("Windows", Text.MB(f.Windows)); if (f.HagsMB is { } h) L("GPU scheduling (HAGS)", Text.MB(h));
        foreach (var a in f.S.Groups.Apps.Where(a => a.MB >= 1)) L(a.Name, Text.MB(a.MB)); return b.ToString().TrimEnd();
    }
    async void Copy(object s, RoutedEventArgs e) { var d = new DataPackage(); d.SetText(Body.Text.Replace("\n", "\r\n")); Clipboard.SetContent(d); CopyButton.Content = "Copied"; await Task.Delay(2000); CopyButton.Content = "Copy"; }
}
