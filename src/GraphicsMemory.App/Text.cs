using System.Globalization;
using GraphicsMemory.Core;
namespace GraphicsMemory.App;

/// <summary>Figures and sentences used on more than one page.</summary>
static class Text
{
    public static string N(double v) => Math.Round(v).ToString("#,0", CultureInfo.InvariantCulture);
    public static string MB(double v) => N(v) + " MB";
    public static string When(DateTime t) => t.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
    public static string List(IReadOnlyList<string> a) => a.Count < 2 ? string.Concat(a) : string.Join(", ", a.Take(a.Count - 1)) + " and " + a[^1];
    public static string Hags(Figures f) => f.S.Hags switch
    {
        Core.Hags.On when f.HagsMB is { } mb => "On \u00b7 Uses " + MB(mb),
        Core.Hags.On when AppState.Current.Settings.Hags.UsesMB is not null => "On \u00b7 No extra usage reported by Windows",
        Core.Hags.On => "On \u00b7 Usage not checked yet",
        Core.Hags.Off when AppState.Current.Settings.Hags.UsesMB is { } mb and >= 1 => "Off \u00b7 Used " + MB(mb) + " when it was on",
        Core.Hags.Off => "Off",
        Core.Hags.NotSupported => "Not supported by this graphics card",
        _ => "Not reported by Windows"
    };
    public static bool HagsCheck(Figures f) => f.S.Hags == Core.Hags.On && AppState.Current.Settings.Hags.UsesMB is null;
    public static string Reserve(Figures f)
    {
        var now = MB(f.Total - f.Limit);
        if (f.Pending) return f.Expected > f.Limit ? $"{now} \u00b7 Restart to release {MB(f.Expected - f.Limit)} for games" : $"{now} \u00b7 Restart to finish your change";
        if (f.Check == CheckState.NoEffect) return $"{now} \u00b7 Your change didn\u2019t take effect";
        if (f.Offer) return $"{now} \u00b7 {MB(f.Advice.BestLimit - f.Limit)} can be released for games";
        if (f.Low) return $"{now} \u00b7 Below the recommended {MB(f.Total - f.Recommended)}";
        return f.Raised ? $"{now} \u00b7 {MB(f.Limit - f.Default)} already released for games" : $"{now} \u00b7 Best setting for your card";
    }
}
