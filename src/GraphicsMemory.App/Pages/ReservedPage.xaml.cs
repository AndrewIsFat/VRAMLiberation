using CommunityToolkit.WinUI.Controls;
using GraphicsMemory.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
namespace GraphicsMemory.App.Pages;

public sealed partial class ReservedPage : StatePage
{
    readonly Dictionary<string, (SettingsCard Card, ToggleSwitch Switch)> _moves = [];
    /// <summary>Opens the page with the sliders showing.</summary>
    public static bool StartCustom; public static Pair? StartPair;
    bool _started, _setting;
    public ReservedPage() => InitializeComponent();

    protected override void Show(Figures f)
    {
        if (!_started)
        {
            _started = _setting = true; var p = StartPair ?? f.S.Values.Effective; Frag.Value = Math.Clamp(p.Frag, Limits.MinFrag, Limits.MaxFrag); Cap.Value = Math.Clamp(p.Cap, Limits.MinCap, Limits.MaxCap); _setting = false;
            Mode.SelectedIndex = StartCustom ? 1 : f.CanRecommend ? 0 : 2; StartCustom = false; StartPair = null;
        }
        ModeBest.IsEnabled = f.CanRecommend; if (!f.CanRecommend && Mode.SelectedIndex == 0) Mode.SelectedIndex = 2;
        Now.Text = Text.MB(f.Total - f.Limit); NowLimit.Text = $"Limit per game: {Text.MB(f.Limit)}"; Best.Text = Text.MB(f.Total - f.Recommended); BestLimit.Text = $"Limit per game: {Text.MB(f.Recommended)}";
        First.IsOpen = f.Offer && f.Free + f.Game <= f.Limit;
        double kept = f.Total - f.Recommended, windows = f.Windows + (f.HagsMB ?? 0);
        string last = f.Advice.Best != Limits.Default ? $"Reserving {Text.MB(kept)} covers what Windows needs and leaves the most for games." : windows > f.Total - f.Default ? "Windows uses more than it reserves, so releasing memory wouldn\u2019t help." : "Staying above the recommended minimum, releasing more would add less than 2% to your card.";
        How.Text = $"1.  Your card has {Text.MB(f.Total)}.\n2.  Windows reserves {Text.MB(f.Total - f.Default)} by default.\n3.  Windows itself uses {Text.MB(windows)}.\n4.  {last}";
        ReleaseCard.Description = f.Pending ? "Restart to finish" : f.Check == CheckState.NoEffect ? "Your change didn\u2019t take effect" : f.Offer ? "Requires admin permission and a restart" : f.Low ? $"Below the recommended {Text.MB(f.Total - f.Recommended)}" : f.Raised ? $"{Text.MB(f.Limit - f.Default)} already released for games" : "Your card already uses the best setting";
        ShowMoves(f); ResetButton.IsEnabled = !f.S.Values.IsDefault; Work(f);
    }
    Pair Custom => new((int)Math.Round(Frag.Value), (int)Math.Round(Cap.Value));
    /// <summary>The values to set, or null when nothing would change.</summary>
    Pair? Target(Figures f)
    {
        Pair? t = Mode.SelectedIndex switch { 0 when f.CanRecommend => f.Advice.Best, 1 => Custom, _ => null }; return t == f.S.Values.Effective ? null : t;
    }
    void Work(Figures f)
    {
        CustomBox.Visibility = If(Mode.SelectedIndex == 1); var target = Target(f); double windows = f.Windows + (f.HagsMB ?? 0);
        long Real(long limit) => (long)Math.Max(0, Math.Min(limit, f.Total - windows));
        var limit = target is { } t ? Limits.LimitMB(f.Total, t) : f.Pending ? f.Expected : f.Limit; var gain = Real(limit) - Real(f.Limit);
        Extra.Text = gain > 0 ? "Up to " + Text.MB(gain) : gain < 0 ? "\u2212" + Text.MB(-gain) : "0 MB";
        ExtraNote.Text = target is not null ? "Estimated until you restart" : f.Pending ? "Restart to finish" : f.Check == CheckState.NoEffect ? "Your change didn\u2019t take effect" : f.Low ? "Below the recommended amount" : "You\u2019re all set";
        if (Mode.SelectedIndex == 1)
        {
            var c = Custom; var l = Limits.LimitMB(f.Total, c); FragText.Text = $"{c.Frag}%"; CapText.Text = $"{c.Cap}%"; CustomResult.Text = $"Windows reserves {Text.MB(f.Total - l)}. Each game can use up to {Text.MB(l)}.";
            var (open, kind, title, text) = Limits.IsLow(f.Total, c) ? (true, InfoBarSeverity.Warning, Actions.LowTitle, Actions.LowText(f.Total))
                : target is null ? (false, InfoBarSeverity.Informational, "", "")
                : l > f.Limit && gain < 1 ? (true, InfoBarSeverity.Informational, "No extra memory for games", $"Windows itself already uses {Text.MB(windows)}.")
                : l < f.Limit ? (true, InfoBarSeverity.Informational, "Less memory for games", $"Each game can use {Text.MB(f.Limit - l)} less than now.") : (false, InfoBarSeverity.Informational, "", "");
            CustomNote.Severity = kind; CustomNote.Title = title; CustomNote.Message = text; if (CustomNote.IsOpen != open) CustomNote.IsOpen = open;
        }
        ApplyButton.IsEnabled = target is not null || Picked().Count > 0;
    }
    void ShowMoves(Figures f)
    {
        var can = f.S.Groups.Apps.Where(a => a.MB >= 1 && Actions.CanMove(a)).ToList();
        foreach (var gone in _moves.Keys.Where(k => can.All(a => a.Key != k)).ToList()) { Moves.Children.Remove(_moves[gone].Card); _moves.Remove(gone); }
        foreach (var a in can)
        {
            if (!_moves.TryGetValue(a.Key, out var m))
            {
                var s = new ToggleSwitch(); s.Toggled += Switched; AutomationProperties.SetName(s, $"Run {a.Name} on the Intel GPU");
                m = (new SettingsCard { Header = $"Run {a.Name} on the Intel GPU", HeaderIcon = new FontIcon { Glyph = "\uE7F8" }, Content = s }, s); _moves[a.Key] = m; Moves.Children.Add(m.Card);
            }
            var d = $"Frees up to {Text.MB(a.MB)}. Restart the app to apply."; if (m.Card.Description as string != d) m.Card.Description = d;
        }
    }
    List<AppUse> Picked() => State.Figures is { } f ? [.. f.S.Groups.Apps.Where(a => _moves.TryGetValue(a.Key, out var m) && m.Switch.IsOn)] : [];
    void Ready() { if (_started && !_setting && State.Figures is { } f) Work(f); }
    void Switched(object s, RoutedEventArgs e) => Ready();
    void ModeChanged(object s, SelectionChangedEventArgs e) => Ready();
    void Slid(object s, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e) => Ready();
    async void Apply(object s, RoutedEventArgs e)
    {
        if (State.Figures is not { } f) return; var moves = Picked();
        if (Target(f) is { } t) await Actions.Release(moves, t); else foreach (var m in moves) await Actions.Move(m);
    }
    async void Reset(object s, RoutedEventArgs e) => await Actions.Reset();
}
