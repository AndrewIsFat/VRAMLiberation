using GraphicsMemory.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
namespace GraphicsMemory.App.Controls;

/// <summary>One bar for the whole card, like Storage in Settings.</summary>
public sealed partial class MemoryBar : UserControl
{
    sealed record Seg(string Name, Border Box, TextBlock Label, ColumnDefinition Column, Grid Item, TextBlock Value, TextBlock Detail) { public double MB; }
    readonly List<Seg> _segs = []; double _total = 1; int _columns; int _shown = -1;
    /// <summary>Names the biggest apps under each entry.</summary>
    public bool Details { get; set; }

    public MemoryBar()
    {
        InitializeComponent();
        Add("Windows", "SegWindows", "SegTextLight"); Add("Overlays and recorders", "SegOverlay", "SegTextDark"); Add("Game", "SegGame", "SegTextDark"); Add("Apps", "SegApps", "SegTextDark"); Add("GPU scheduling (HAGS)", "SegHags", "SegTextDark"); Add("Free", "SegFree", "TextFillColorPrimaryBrush");
        Bar.SizeChanged += (_, _) => Labels();
    }
    void Add(string name, string color, string text)
    {
        const string ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'";
        var box = (Border)XamlReader.Load($"<Border {ns} CornerRadius='4' Margin='0,0,2,0' Background='{{ThemeResource {color}}}'><TextBlock Style='{{StaticResource CaptionTextBlockStyle}}' Margin='7,0,4,0' VerticalAlignment='Center' TextWrapping='NoWrap' Foreground='{{ThemeResource {text}}}' /></Border>");
        var item = (Grid)XamlReader.Load($"<Grid {ns} ColumnSpacing='10'><Grid.ColumnDefinitions><ColumnDefinition Width='Auto' /><ColumnDefinition /><ColumnDefinition Width='Auto' /></Grid.ColumnDefinitions><Border Width='12' Height='12' CornerRadius='3' Margin='0,4,0,0' VerticalAlignment='Top' Background='{{ThemeResource {color}}}' /><StackPanel Grid.Column='1'><TextBlock TextWrapping='Wrap' /><TextBlock Style='{{StaticResource Sub}}' Visibility='Collapsed' /></StackPanel><TextBlock Grid.Column='2' Foreground='{{ThemeResource TextFillColorSecondaryBrush}}' /></Grid>");
        var col = new ColumnDefinition { Width = new(0) }; Grid.SetColumn(box, Bar.ColumnDefinitions.Count); Bar.ColumnDefinitions.Add(col); Bar.Children.Add(box);
        var words = (StackPanel)item.Children[1]; ((TextBlock)words.Children[0]).Text = name; Legend.Children.Add(item);
        _segs.Add(new(name, box, (TextBlock)box.Child, col, item, (TextBlock)item.Children[2], (TextBlock)words.Children[1]));
    }

    public void Show(Figures f)
    {
        _total = f.Total; double[] mb = [f.Windows, f.Overlays, f.Game, f.Apps, f.HagsMB ?? 0, f.Free];
        for (var i = 0; i < _segs.Count; i++)
        {
            var s = _segs[i]; s.MB = mb[i]; var on = mb[i] >= 0.5; var v = on ? Visibility.Visible : Visibility.Collapsed;
            s.Column.Width = new(on ? mb[i] : 0, GridUnitType.Star); s.Column.MinWidth = on ? 6 : 0; s.Box.Visibility = s.Item.Visibility = v;
            s.Label.Text = s.Value.Text = Text.MB(mb[i]); var t = $"{s.Name}: {Text.MB(mb[i])}";
            if ((ToolTipService.GetToolTip(s.Box) as string) != t) { ToolTipService.SetToolTip(s.Box, t); AutomationProperties.SetName(s.Box, t); }
            var names = !Details ? "" : s.Name switch { "Overlays and recorders" => Names(f, AppKind.Overlay), "Apps" => Names(f, AppKind.App), _ => "" };
            s.Detail.Text = names; s.Detail.Visibility = names == "" ? Visibility.Collapsed : Visibility.Visible;
        }
        LimitPart.Width = new(Math.Min(f.Limit, f.Total), GridUnitType.Star); RestPart.Width = new(Math.Max(0, f.Total - f.Limit), GridUnitType.Star);
        LimitText.Text = $"Limit per game: {Text.MB(f.Limit)}"; Labels(); Arrange();
    }
    static string Names(Figures f, AppKind k) => string.Join(" \u00b7 ", f.S.Groups.Apps.Where(a => a.Kind == k && a.MB >= 1).Take(5).Select(a => $"{a.Name} {Text.N(a.MB)}"));
    void Labels() { foreach (var s in _segs) s.Label.Visibility = Bar.ActualWidth * s.MB / _total >= 58 ? Visibility.Visible : Visibility.Collapsed; }
    void LegendSize(object o, SizeChangedEventArgs e) => Arrange();
    void Arrange()
    {
        var on = _segs.Where(s => s.Item.Visibility == Visibility.Visible).ToList(); var w = Legend.ActualWidth; var cols = w <= 0 ? 3 : Math.Clamp((int)(w / 230), 1, Details ? 2 : 3);
        var mask = _segs.Aggregate(0, (m, s) => m * 2 + (s.Item.Visibility == Visibility.Visible ? 1 : 0)); if (cols == _columns && mask == _shown) return; _columns = cols; _shown = mask;
        Legend.ColumnDefinitions.Clear(); Legend.RowDefinitions.Clear(); for (var i = 0; i < cols; i++) Legend.ColumnDefinitions.Add(new()); for (var i = 0; i <= on.Count / cols; i++) Legend.RowDefinitions.Add(new() { Height = GridLength.Auto });
        for (var i = 0; i < on.Count; i++) { Grid.SetColumn(on[i].Item, i % cols); Grid.SetRow(on[i].Item, i / cols); }
    }
}
