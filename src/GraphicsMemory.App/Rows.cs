using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using GraphicsMemory.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
namespace GraphicsMemory.App;

/// <summary>One app in a list. Updated in place, so the list stays calm while figures change.</summary>
public sealed partial class AppRow : ObservableObject
{
    public AppUse Use { get; private set; }
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Note { get; set; } = "";
    [ObservableProperty] public partial string Size { get; set; } = "";
    [ObservableProperty] public partial string Button { get; set; } = "";
    [ObservableProperty] public partial bool Ticked { get; set; }
    [ObservableProperty] public partial int ChoiceIndex { get; set; }
    [ObservableProperty] public partial ImageSource? Icon { get; set; }
    [ObservableProperty] public partial Visibility NoteShown { get; set; }
    [ObservableProperty] public partial Visibility ButtonShown { get; set; }
    [ObservableProperty] public partial Visibility ChoiceShown { get; set; }
    [ObservableProperty] public partial Visibility MoveShown { get; set; }
    [ObservableProperty] public partial Visibility GlyphShown { get; set; } = Visibility.Visible;
    public string Glyph => Use.Kind switch { AppKind.Overlay => "\uE7C8", AppKind.Game => "\uE7FC", _ => "\uECAA" };
    public string ChoiceName => $"What to do with {Name}";
    public string ButtonName => $"{Button} {(Use.Action == AppAction.OpenOther ? "" : Name)}".Trim();
    public string MoveName => $"Use Intel GPU for {Name}";
    public string TickName => $"{Name}, {Size}";
    static readonly Dictionary<string, ImageSource?> Icons = new(StringComparer.OrdinalIgnoreCase);

    public AppRow(AppUse a) { Use = a; Update(a); _ = LoadIcon(); }
    public void Update(AppUse a)
    {
        Use = a; Name = a.Name; Note = a.Note; Size = Text.MB(a.MB); Ticked = AppState.Current.IsTicked(a); ChoiceIndex = (int)a.Choice;
        Button = a.Action switch { AppAction.Close => "Close", AppAction.End => "End", AppAction.OpenOther => "Open " + a.Opens, _ => "" };
        NoteShown = Show(a.Note != ""); ButtonShown = Show(Button != ""); ChoiceShown = Show(a.AskChoice);
        MoveShown = Show(Actions.CanMove(a));
    }
    static Visibility Show(bool b) => b ? Visibility.Visible : Visibility.Collapsed;
    async Task LoadIcon()
    {
        if (Use.Path is not { } p) return;
        if (!Icons.TryGetValue(p, out var img))
        {
            try
            {
                var f = await Windows.Storage.StorageFile.GetFileFromPathAsync(p);
                using var t = await f.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.SingleItem, 32);
                if (t is not null) { var b = new BitmapImage(); await b.SetSourceAsync(t); img = b; }
            }
            catch (Exception) { }
            Icons[p] = img;
        }
        if (img is not null) { Icon = img; GlyphShown = Visibility.Collapsed; }
    }

    /// <summary>Keeps the order while the page is open. New apps go where their size puts them.</summary>
    public static void Sync(ObservableCollection<AppRow> rows, IReadOnlyList<AppUse> now)
    {
        for (var i = rows.Count - 1; i >= 0; i--) if (!now.Any(a => a.Key == rows[i].Use.Key)) rows.RemoveAt(i);
        foreach (var a in now)
        {
            if (rows.FirstOrDefault(r => r.Use.Key == a.Key) is { } r) { r.Update(a); continue; }
            var at = 0; while (at < rows.Count && rows[at].Use.MB >= a.MB) at++;
            rows.Insert(at, new AppRow(a));
        }
    }
}
