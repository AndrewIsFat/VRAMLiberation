namespace GraphicsMemory.Core;

/// <summary>What games can get: now, after closing apps, after releasing reserved memory. In MB.</summary>
public sealed record Space(double Now, double AfterClose, double AfterRelease, double Reserved, double Free)
{
    public static Space Of(double card, double used, double game, double limit, double bestLimit, double selected)
    {
        var free = Math.Max(0, card - used);
        double At(double lim, double sel) => Math.Min(lim, free + game + sel);
        return new(At(limit, 0), At(limit, selected), At(Math.Max(limit, bestLimit), selected), card - limit, free);
    }
}

/// <summary>Learns how much GPU scheduling uses: the graphics system's memory with it on, minus with it off.</summary>
public sealed class HagsUsage
{
    public double? OnMB { get; set; }
    public double? OffMB { get; set; }
    public double? UsesMB => OnMB is { } a && OffMB is { } b ? Math.Max(0, a - b) : null;
    public void Learn(Hags state, double systemMB, bool gameRunning) { if (gameRunning || systemMB <= 0) return; if (state == Hags.On) OnMB = systemMB; else if (state == Hags.Off) OffMB = systemMB; }
}

/// <summary>The middle of the last readings, so advice does not follow every small change.</summary>
public sealed class Steady(int size = 60)
{
    readonly Queue<double> _q = new();
    public void Add(double v) { _q.Enqueue(v); while (_q.Count > size) _q.Dequeue(); }
    public double? Value { get { if (_q.Count == 0) return null; var s = _q.Order().ToArray(); return s[s.Length / 2]; } }
}

/// <summary>Windows' per-app graphics choice: "AutoHDREnable=1;GpuPreference=1;". Other settings in the same text stay.</summary>
public static class GpuChoice
{
    public const string Path = @"Software\Microsoft\DirectX\UserGpuPreferences";
    public static int? Get(string? text) => Split(text).Where(p => IsGpu(p)).Select(p => int.TryParse(p.AsSpan(p.IndexOf('=') + 1), out var n) ? n : (int?)null).FirstOrDefault();
    /// <param name="value">1 = built-in graphics, null = leave the choice to Windows.</param>
    /// <returns>The new text, or null if nothing is left and the value can be deleted.</returns>
    public static string? Set(string? text, int? value)
    {
        var p = Split(text).Where(x => !IsGpu(x)).ToList(); if (value is { } v) p.Add($"GpuPreference={v}");
        return p.Count == 0 ? null : string.Join(';', p) + ";";
    }
    static bool IsGpu(string p) => p.StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase);
    static IEnumerable<string> Split(string? t) => (t ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static int? Read(string exePath, string path = Path) { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(path); return Get(k?.GetValue(exePath) as string); }
    public static void Write(string exePath, int? value, string path = Path)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(path, true);
        if (Set(k.GetValue(exePath) as string, value) is { } t) k.SetValue(exePath, t, Microsoft.Win32.RegistryValueKind.String); else k.DeleteValue(exePath, false);
    }
}
