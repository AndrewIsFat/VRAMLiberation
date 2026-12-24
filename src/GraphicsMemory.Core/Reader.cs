namespace GraphicsMemory.Core;

/// <summary>Everything read from Windows at one moment.</summary>
public sealed record Snapshot(Adapter? Card, Adapter? Second, long Limit, double Used, Hags Hags, Grouped Groups, LimitState Values, bool ReadOk);

public interface IReader : IDisposable { Snapshot Read(IReadOnlyDictionary<string, Choice> choices); }

public sealed class LiveReader : IReader
{
    readonly Counters _counters = new(); readonly ProcessLookup _lookup = new(StoreNames.Find); readonly ILimitStore _store = RegistryLimitStore.Windows();
    long _highest; long _luid;
    public Snapshot Read(IReadOnlyDictionary<string, Choice> choices)
    {
        var all = Native.Adapters(); var values = Values(); var empty = new Grouped([], [], 0, 0);
        if (Adapter.Main(all) is not { } card) return new(null, null, 0, 0, Hags.Unknown, empty, values, true);
        if (card.Luid != _luid) { _luid = card.Luid; _highest = 0; }
        // Windows can lower the limit for a while when the card is full, so the highest one seen counts
        _highest = Math.Max(_highest, card.LimitMB ?? 0);
        var limit = _highest > 0 ? Math.Min(_highest, (long)card.MemoryMB) : Limits.LimitMB(card.MemoryMB, values.Effective);
        var hags = Native.GpuScheduling(card.Luid); var second = Adapter.Second(all, card);
        if (_counters.Read(card.Luid) is not { } r) return new(card, second, limit, 0, hags, empty, values, false);
        var g = AppGrouper.Group(r.UsedMB, r.ByProcess, _lookup.Look(r.ByProcess.Keys), Native.Windows(), choices, Environment.ProcessId);
        return new(card, second, limit, Math.Min(card.MemoryMB, Math.Max(r.UsedMB, g.WindowsMB + g.Apps.Sum(a => a.MB))), hags, g, values, true);
    }
    LimitState Values() { try { return _store.Read(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return LimitState.Untouched; } }
    public void Dispose() => _counters.Dispose();
}
