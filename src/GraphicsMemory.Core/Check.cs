namespace GraphicsMemory.Core;

public enum CheckState { Nothing, RestartNeeded, Worked, NoEffect, Unclear }

/// <summary>Compares the limit Windows really gives with what the values should give.</summary>
public static class RestartCheck
{
    public const long Margin = 16;
    /// <param name="changed">When the values were last changed.</param>
    /// <param name="boot">When Windows was started.</param>
    /// <param name="expected">Limit that follows from the values now, in MB.</param>
    /// <param name="actual">Highest limit seen since the app was opened, in MB. Windows can lower it for a while when the card is full.</param>
    /// <param name="previous">Limit before the change.</param>
    public static CheckState Compare(DateTime? changed, DateTime boot, long expected, long? actual, long previous)
    {
        if (changed is not { } t) return CheckState.Nothing;
        if (t > boot) return expected == previous || actual is { } now && Math.Abs(now - expected) <= Margin ? CheckState.Nothing : CheckState.RestartNeeded;
        if (actual is not { } a) return CheckState.Unclear;
        if (Math.Abs(a - expected) <= Margin) return CheckState.Worked;
        return Math.Abs(a - previous) <= Margin ? CheckState.NoEffect : CheckState.Unclear;
    }
}
