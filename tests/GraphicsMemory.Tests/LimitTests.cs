using GraphicsMemory.Core;
namespace GraphicsMemory.Tests;

[TestClass] public class LimitTests
{
    [TestMethod]
    [DataRow(3962, 10, 5, 3367)] // measured on the real card before the change
    [DataRow(3962, 4, 2, 3724)]  // measured on the real card after the change
    [DataRow(8192, 10, 5, 7424)] // both ceilings reached
    [DataRow(24576, 10, 5, 23808)]
    public void Limit(double card, int f, int c, int expected) => Assert.AreEqual(expected, Limits.LimitMB(card, new(f, c)));

    [TestMethod]
    [DataRow(3962, 218, 4, 2, 3724)]
    [DataRow(6144, 200, 3, 2, 5836)]
    [DataRow(8192, 260, 3, 2, 7782)]
    [DataRow(10240, 260, 3, 2, 9728)]
    public void Raises(double card, double windows, int f, int c, int limit)
    {
        var a = Limits.Advise(card, windows, Limits.Default);
        Assert.IsTrue(a.CanRaise); Assert.AreEqual(new Pair(f, c), a.Best); Assert.AreEqual(limit, a.BestLimit); Assert.IsGreaterThan(99, a.Gain);
    }
    [TestMethod] [DataRow(12288)] [DataRow(16384)] [DataRow(24576)]
    public void LeavesBigCards(double card) { var a = Limits.Advise(card, 300, Limits.Default); Assert.IsFalse(a.CanRaise); Assert.AreEqual(Limits.Default, a.Best); }

    [TestMethod] public void AlreadyRaisedStays() { var a = Limits.Advise(3962, 218, new(4, 2)); Assert.IsFalse(a.CanRaise); Assert.AreEqual(3724, a.BestLimit); }
    [TestMethod] public void SmallChangesDoNotMoveTheAdvice() { foreach (var w in new[] { 120.0, 218, 240, 270 }) Assert.AreEqual(new Pair(4, 2), Limits.Advise(3962, w, new(4, 2)).Best); }
    [TestMethod] public void TooHighIsNotKept() => Assert.AreEqual(new Pair(4, 2), Limits.Advise(3962, 100, new(2, 1)).Best);
    [TestMethod] public void NoGainWhenWindowsHoldsMore() => Assert.IsFalse(Limits.Advise(3962, 600, Limits.Default).CanRaise);
    [TestMethod] public void NoCard() => Assert.IsFalse(Limits.Advise(0, 0, Limits.Default).CanRaise);

    [TestMethod] public void NeverUnsafeForAnyCard()
    {
        for (var card = 1024; card <= 49152; card += 128)
            for (var w = 0; w <= 1500; w += 50)
            {
                var a = Limits.Advise(card, w, Limits.Default);
                if (!a.CanRaise) { Assert.AreEqual(Limits.Default, a.Best); continue; }
                Assert.IsTrue(Limits.IsAllowed(a.Best)); Assert.IsFalse(Limits.IsLow(card, a.Best)); Assert.IsGreaterThan(1, a.Best.Frag); Assert.IsGreaterThan(4, a.Best.Sum); Assert.IsLessThanOrEqualTo(card * 0.95 + 1, (double)a.BestLimit); Assert.IsGreaterThanOrEqualTo(Math.Max(230, w) - 1.0, card - (double)a.BestLimit);
            }
    }
    [TestMethod]
    [DataRow(3962, 4, 2, false, 357)] [DataRow(3962, 3, 2, true, 377)] [DataRow(3962, 1, 1, true, 377)] // Windows holds 218 itself, so games never gain more
    [DataRow(12288, 3, 2, false, 153)] [DataRow(12288, 2, 1, true, 399)] [DataRow(12288, 1, 1, true, 468)]
    [DataRow(16384, 3, 1, true, 113)] [DataRow(24576, 1, 1, true, 276)] [DataRow(24576, 10, 5, false, 0)]
    public void CustomOnAnyCard(double card, int f, int c, bool warns, int gain)
    {
        var p = new Pair(f, c); Assert.IsTrue(Limits.IsAllowed(p)); Assert.AreEqual(warns, Limits.IsLow(card, p)); Assert.AreEqual(gain, Limits.Gain(card, card < 5000 ? 218 : 300, Limits.Default, p), 1);
    }
    [TestMethod] public void WindowsDefaultNeverWarns() { for (var card = 512; card <= 98304; card += 128) Assert.IsFalse(Limits.IsLow(card, Limits.Default)); }
    [TestMethod] public void TooLowGetsTheRecommendedBack() { Assert.AreEqual(new Pair(4, 2), Limits.Advise(3962, 218, new(1, 1)).Best); Assert.AreEqual(Limits.Default, Limits.Advise(16384, 300, new(1, 1)).Best); }
    [TestMethod] public void SpaceNeverAddsBothGains()
    {
        var s = Space.Of(3962, 389, 0, 3367, 3724, 148);
        Assert.AreEqual(3367, s.Now); Assert.AreEqual(3367, s.AfterClose); Assert.AreEqual(3721, s.AfterRelease);
        Assert.AreEqual(3133, Space.Of(3962, 3879, 3050, 3724, 3724, 0).Now);
    }
    static readonly DateTime Boot = new(2026, 12, 23, 1, 43, 0);
    [TestMethod] public void AfterRestart()
    {
        Assert.AreEqual(CheckState.Nothing, RestartCheck.Compare(null, Boot, 3367, 3367, 3367));
        Assert.AreEqual(CheckState.RestartNeeded, RestartCheck.Compare(Boot.AddHours(1), Boot, 3724, 3367, 3367));
        Assert.AreEqual(CheckState.Nothing, RestartCheck.Compare(Boot.AddHours(1), Boot, 3367, 3367, 3724)); // changed and changed back before a restart
        Assert.AreEqual(CheckState.RestartNeeded, RestartCheck.Compare(Boot.AddHours(1), Boot, 3883, 3724, 3724));
        Assert.AreEqual(CheckState.Worked, RestartCheck.Compare(Boot.AddHours(-1), Boot, 3724, 3724, 3367));
        Assert.AreEqual(CheckState.NoEffect, RestartCheck.Compare(Boot.AddHours(-1), Boot, 3724, 3367, 3367));
        Assert.AreEqual(CheckState.Unclear, RestartCheck.Compare(Boot.AddHours(-1), Boot, 3724, 2900, 3367));
        Assert.AreEqual(CheckState.Unclear, RestartCheck.Compare(Boot.AddHours(-1), Boot, 3724, null, 3367));
    }
}
