using GraphicsMemory.Core;
namespace GraphicsMemory.Tests;

[TestClass] public class AppTests
{
    static readonly Dictionary<string, Choice> None = [];
    static Grouped Run(double used, (Facts F, double MB)[] p, IReadOnlyList<Native.AppWindow>? w = null, Dictionary<string, Choice>? c = null, int self = 0) => AppGrouper.Group(used, p.ToDictionary(x => x.F.Pid, x => x.MB), p.ToDictionary(x => x.F.Pid, x => x.F), w ?? [], c ?? None, self);
    const string PF = @"C:\Program Files\";

    [TestMethod] public void WindowsIsWhatAppsDoNotHold()
    {   // the desktop's own counter says 748 MB on a card that holds 390
        var g = Run(390, [(new(4, "System", WindowsPart: true), 4), (new(10, "dwm", WindowsPart: true), 748), (new(11, "explorer", @"C:\Windows\explorer.exe", WindowsPart: true), 115), (new(12, "csrss", WindowsPart: true), 18), (new(20, "brave", PF + "brave.exe"), 100), (new(21, "brave", PF + "brave.exe"), 6)]);
        Assert.AreEqual(284, g.WindowsMB); Assert.AreEqual(284, g.WindowsParts.Sum(p => p.MB)); Assert.AreEqual(4, g.SystemMB);
        var b = g.Apps.Single(); Assert.AreEqual("Brave", b.Name); Assert.AreEqual(106, b.MB); Assert.HasCount(2, b.Processes); Assert.IsTrue(b.Selected); Assert.IsTrue(b.Movable);
    }
    [TestMethod] public void UnknownAppIsNeverTickedByItself()
    {
        var f = new Facts(5, "xhelper", PF + "x.exe"); var a = Run(100, [(f, 40)]).Apps.Single();
        Assert.AreEqual("xhelper.exe", a.Name); Assert.AreEqual("Unknown publisher \u00b7 Background app", a.Note); Assert.AreEqual(AppAction.End, a.Action); Assert.IsFalse(a.Selected); Assert.IsTrue(a.AskChoice);
        Assert.AreEqual(AppAction.Close, Run(100, [(f, 40)], [new(1, 5, false)]).Apps.Single().Action);
        Assert.IsTrue(Run(100, [(f, 40)], c: new() { ["xhelper.exe"] = Choice.Always }).Apps.Single().Selected);
        Assert.AreEqual(AppAction.None, Run(100, [(f, 40)], c: new() { ["xhelper.exe"] = Choice.Never }).Apps.Single().Action);
        Assert.AreEqual(AppKind.Game, Run(100, [(f, 40)], c: new() { ["xhelper.exe"] = Choice.Game }).Apps.Single().Kind);
    }
    [TestMethod] public void GamesAreFound()
    {
        Assert.AreEqual(AppKind.Game, Run(900, [(new(5, "g", @"D:\SteamLibrary\steamapps\common\G\g.exe"), 800)]).Apps.Single().Kind);
        Assert.AreEqual(AppKind.Game, Run(900, [(new(5, "g", @"D:\G\g.exe"), 800)], [new(1, 5, true)]).Apps.Single().Kind);
        Assert.AreEqual(AppAction.None, Run(900, [(new(5, "g", @"D:\G\g.exe"), 800)], [new(1, 5, true)]).Apps.Single().Action);
        Assert.AreEqual(AppKind.App, Run(900, [(new(5, "chrome", PF + "chrome.exe"), 800)], [new(1, 5, true)]).Apps.Single().Kind); // a full-screen video is not a game
    }
    [TestMethod] public void KeptAppsHaveNoButton()
    {
        foreach (var exe in new[] { "MSIAfterburner", "RTSS" }) { var a = Run(50, [(new(5, exe, PF + "a.exe"), 10)]).Apps.Single(); Assert.AreEqual(AppAction.None, a.Action); Assert.IsFalse(a.Selected); }
        Assert.AreEqual(AppAction.None, Run(50, [(new(5, "chrome", PF + "a.exe", Elevated: true), 10)]).Apps.Single().Action);
        Assert.AreEqual(AppKind.Self, Run(50, [(new(5, "GraphicsMemory", PF + "a.exe"), 10)], self: 5).Apps.Single().Kind);
        Assert.AreEqual("Don HO \u00b7 Background app", Run(50, [(new(5, "n", PF + "a.exe", Company: "Don HO don.h@example.com"), 10)]).Apps.Single().Note);
        Assert.IsEmpty(Run(50, [(new(5, "nvcontainer", PF + "a.exe"), 10)]).Apps);
    }
    [TestMethod] public void ProcessesOfOneAppAreAddedUp() => Assert.HasCount(1, Run(50, [(new(5, "PowerToys.Peek.UI", PF + "a.exe"), 1), (new(6, "PowerToys.ColorPickerUI", PF + "b.exe"), 1)]).Apps);
    [TestMethod] public void SharedMemoryCannotMakeWindowsNegative() => Assert.AreEqual(0, Run(50, [(new(5, "a", PF + "a.exe"), 80)]).WindowsMB);

    [TestMethod] public void CounterNames() { Assert.AreEqual(0x15101L, Counters.Luid("pid_1234_luid_0x00000000_0x00015101_phys_0")); Assert.AreEqual(0x100015101L, Counters.Luid("luid_0x00000001_0x00015101_phys_0")); Assert.AreEqual(1234, Counters.Pid("pid_1234_luid_0x0_0x1_phys_0")); Assert.IsNull(Counters.Pid("luid_0x0_0x1")); Assert.IsNull(Counters.Luid("nonsense")); }
    [TestMethod] public void GpuChoiceKeepsOtherSettings()
    {
        Assert.AreEqual("AutoHDREnable=1;GpuPreference=1;", GpuChoice.Set("GpuPreference=2;AutoHDREnable=1;", 1)); Assert.AreEqual("AutoHDREnable=1;", GpuChoice.Set("AutoHDREnable=1;GpuPreference=1;", null));
        Assert.AreEqual("GpuPreference=1;", GpuChoice.Set(null, 1)); Assert.IsNull(GpuChoice.Set("GpuPreference=1;", null)); Assert.AreEqual(1, GpuChoice.Get("SwapEffectUpgradeEnable=1;GpuPreference=1;")); Assert.IsNull(GpuChoice.Get("AutoHDREnable=1;"));
    }
    [TestMethod] public void GpuChoiceOnAScratchKey()
    {
        const string root = @"Software\GraphicsMemoryTest2"; var path = root + @"\" + Guid.NewGuid().ToString("N");
        try
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(path)) k.SetValue(@"C:\a.exe", "AutoHDREnable=1;GpuPreference=2;");
            Assert.AreEqual(2, GpuChoice.Read(@"C:\a.exe", path)); GpuChoice.Write(@"C:\a.exe", 1, path); Assert.AreEqual(1, GpuChoice.Read(@"C:\a.exe", path)); GpuChoice.Write(@"C:\a.exe", 2, path);
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(path)) Assert.AreEqual("AutoHDREnable=1;GpuPreference=2;", k!.GetValue(@"C:\a.exe"));
            GpuChoice.Write(@"C:\b.exe", 1, path); GpuChoice.Write(@"C:\b.exe", null, path); using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(path)) Assert.IsNull(k!.GetValue(@"C:\b.exe"));
        }
        finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(root, false); }
    }
    [TestMethod] public void HagsNeedsBothFigures() { var h = new HagsUsage(); h.Learn(Hags.Off, 4, false); Assert.IsNull(h.UsesMB); h.Learn(Hags.On, 900, true); Assert.IsNull(h.UsesMB); h.Learn(Hags.On, 154, false); Assert.AreEqual(150, h.UsesMB); }
    [TestMethod] public void MiddleValue() { var s = new Steady(3); Assert.IsNull(s.Value); foreach (var v in new[] { 999.0, 200, 900, 210 }) s.Add(v); Assert.AreEqual(210, s.Value); }
    [TestMethod] public void CardChoice()
    {
        var nv = new Adapter("NVIDIA GeForce RTX 4060 Laptop GPU", 0x10DE, 1, 3962, 1, false, 3724); var intel = new Adapter("Intel(R) UHD Graphics", 0x8086, 2, 128, 1, false, 11422); var soft = new Adapter("Microsoft Basic Render Driver", 0x1414, 3, 0, 0, true, 0);
        Assert.AreEqual(nv, Adapter.Main([intel, soft, nv])); Assert.IsNull(Adapter.Main([intel, soft])); Assert.AreEqual(intel, Adapter.Second([nv, intel, soft], nv)); Assert.AreEqual("GeForce RTX 4060 Laptop", nv.ShortName); Assert.AreEqual(4, nv.BoxGB);
        var arc = new Adapter("Intel(R) Arc(TM) B580 Graphics", 0x8086, 4, 12200, 1, false, null); Assert.AreEqual(arc, Adapter.Main([intel, arc])); Assert.AreEqual(12, arc.BoxGB);
    }
}
