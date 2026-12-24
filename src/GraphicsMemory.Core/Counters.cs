using System.Globalization;
namespace GraphicsMemory.Core;

public sealed record CounterReading(double UsedMB, IReadOnlyDictionary<int, double> ByProcess);

/// <summary>Windows' own counters, the same ones Task Manager uses.</summary>
public sealed unsafe class Counters : IDisposable
{
    nint _query, _card, _process;
    public Counters()
    {
        if (Native.PdhOpenQueryW(0, 0, out _query) != 0) return;
        if (Native.PdhAddEnglishCounterW(_query, @"\GPU Adapter Memory(*)\Dedicated Usage", 0, out _card) != 0) _card = 0;
        if (Native.PdhAddEnglishCounterW(_query, @"\GPU Process Memory(*)\Dedicated Usage", 0, out _process) != 0) _process = 0;
    }
    public CounterReading? Read(long luid)
    {
        if (_card == 0 || Native.PdhCollectQueryData(_query) != 0) return null;
        double? used = null; var by = new Dictionary<int, double>();
        foreach (var (name, value) in Items(_card)) if (Luid(name) == luid) used = (used ?? 0) + value / 1048576.0;
        if (_process != 0) foreach (var (name, value) in Items(_process)) if (Luid(name) == luid && Pid(name) is { } pid) by[pid] = by.GetValueOrDefault(pid) + value / 1048576.0;
        return used is { } u ? new(u, by) : null;
    }
    static List<(string, long)> Items(nint counter)
    {
        const uint Large = 0x400, More = 0x800007D2; var r = new List<(string, long)>();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            uint size = 0; if ((uint)Native.PdhGetFormattedCounterArrayW(counter, Large, ref size, out _, null) != More) return r;
            size += 4096; var buf = new byte[size];
            fixed (byte* b = buf)
            {
                var e = (uint)Native.PdhGetFormattedCounterArrayW(counter, Large, ref size, out var n, b);
                if (e == More) continue; if (e != 0) return r;
                var it = (Native.PdhItem*)b; for (uint i = 0; i < n; i++) if (it[i].Status <= 1) r.Add((new string(it[i].Name), it[i].Value));
            }
            return r;
        }
        return r;
    }
    /// <summary>pid_1234_luid_0x00000000_0x00015101_phys_0</summary>
    internal static long? Luid(string n)
    {
        var p = n.Split('_'); var i = Array.IndexOf(p, "luid");
        return i >= 0 && i + 2 < p.Length && Hex(p[i + 1]) is { } hi && Hex(p[i + 2]) is { } lo ? (long)hi << 32 | lo : null;
        static uint? Hex(string s) => s.StartsWith("0x") && uint.TryParse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? v : null;
    }
    internal static int? Pid(string n) { var p = n.Split('_'); return p.Length > 1 && p[0] == "pid" && int.TryParse(p[1], out var v) ? v : null; }
    public void Dispose() { if (_query != 0) Native.PdhCloseQuery(_query); _query = _card = _process = 0; }
}
