namespace GraphicsMemory.Core;

/// <summary>The two percentages Windows keeps aside.</summary>
public readonly record struct Pair(int Frag, int Cap) { public int Sum => Frag + Cap; }

public sealed record Advice(Pair Best, long DefaultLimit, long BestLimit, bool CanRaise, long Gain);

/// <summary>
/// Windows' limit of card memory for one program (found on Windows 11 build 22631):
/// card - min(Frag %, 512 MB) - min(Cap %, 256 MB). All figures in MB.
/// </summary>
public static class Limits
{
    public static readonly Pair Default = new(10, 5);
    /// <summary>What a person can choose, on any card. 0 is left out: what Windows does with it is not known.</summary>
    public const int MinFrag = 1, MaxFrag = 10, MinCap = 1, MaxCap = 5;
    /// <summary>The app itself never recommends less than this.</summary>
    const int BestMinFrag = 2, BestMinSum = 5;
    public const double FragCeiling = 512, CapCeiling = 256;
    /// <summary>Never keep less than this, whatever the card.</summary>
    public const double MinKept = 230, MinKeptShare = 0.05;
    /// <summary>A change must be worth a restart.</summary>
    public const double WorthMB = 100, WorthShare = 0.02;

    public static double Kept(double card, Pair p) => Math.Min(card * p.Frag / 100, FragCeiling) + Math.Min(card * p.Cap / 100, CapCeiling);
    public static long LimitMB(double card, Pair p) => (long)Math.Floor(card - Kept(card, p));
    public static bool IsAllowed(Pair p) => p.Frag is >= MinFrag and <= MaxFrag && p.Cap is >= MinCap and <= MaxCap;
    static bool CanAdvise(Pair p) => IsAllowed(p) && p.Frag >= BestMinFrag && p.Sum >= BestMinSum;
    /// <summary>Keeping less than this gives a warning. Never more than Windows' own default.</summary>
    public static double WarnBelow(double card) => Math.Min(Math.Max(MinKept, card * MinKeptShare), Kept(card, Default));
    public static bool IsLow(double card, Pair p) => Kept(card, p) < WarnBelow(card) - 0.5;
    /// <summary>What games gain or lose between two pairs, in MB. Memory that Windows itself holds does not count.</summary>
    public static long Gain(double card, double windows, Pair from, Pair to)
    {
        long Real(Pair p) => (long)Math.Max(0, Math.Min(LimitMB(card, p), card - windows));
        return Real(to) - Real(from);
    }

    /// <summary>
    /// The best pair for a card. Keeps at least what Windows itself holds, so a game is never promised memory that is taken.
    /// </summary>
    /// <param name="card">Card memory in MB.</param>
    /// <param name="windows">What Windows itself typically holds, in MB.</param>
    /// <param name="current">The pair in force now.</param>
    public static Advice Advise(double card, double windows, Pair current)
    {
        var def = LimitMB(card, Default);
        var none = new Advice(Default, def, def, false, 0);
        if (card <= 0) return none;
        var floor = Math.Max(MinKept, card * MinKeptShare);
        var keep = Math.Max(floor, windows);
        Pair? best = null;
        for (var f = BestMinFrag; f <= MaxFrag; f++)
            for (var c = MinCap; c <= MaxCap; c++)
            {
                var p = new Pair(f, c);
                if (!CanAdvise(p) || Kept(card, p) < keep - 0.5) continue;
                if (best is not { } b || Better(card, p, b)) best = p;
            }
        // within one point of a safe setting that is already there: leave it, so the advice does not jump around
        if (current != Default && CanAdvise(current) && Kept(card, current) >= floor - 0.5 && best is { } x && Math.Abs(x.Sum - current.Sum) <= 1) best = current;
        if (best is not { } pick) return none;
        var gain = Gain(card, windows, Default, pick);
        if (gain < Math.Max(WorthMB, card * WorthShare)) return none;
        var limit = LimitMB(card, pick);
        return new Advice(pick, def, limit, LimitMB(card, current) < limit, gain);
    }

    static bool Better(double card, Pair a, Pair b)
    {
        double ka = Kept(card, a), kb = Kept(card, b);
        if (Math.Abs(ka - kb) > 0.01) return ka < kb;
        return Math.Abs(a.Frag - 2 * a.Cap) < Math.Abs(b.Frag - 2 * b.Cap); // like Windows' own 10 and 5
    }
}
