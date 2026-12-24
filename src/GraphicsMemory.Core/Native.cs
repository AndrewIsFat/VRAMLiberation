using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
namespace GraphicsMemory.Core;

/// <summary>Calls into Windows. Everything here only reads, except closing windows.</summary>
public static unsafe partial class Native
{
    [LibraryImport("advapi32.dll")] private static partial int RegQueryInfoKeyW(nint k, nint a, nint b, nint c, nint d, nint e, nint f, nint g, nint h, nint i, nint j, out long lastWrite);
    public static DateTime? LastWrite(RegistryKey k) => RegQueryInfoKeyW(k.Handle.DangerousGetHandle(), 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, out var t) == 0 ? DateTime.FromFileTime(t) : null;

    // ---- cards (DXGI)
    [LibraryImport("dxgi.dll")] private static partial int CreateDXGIFactory1(Guid* iid, nint* factory);
    [StructLayout(LayoutKind.Sequential)] struct Desc1 { public fixed char Name[128]; public uint Vendor, Device, SubSys, Rev; public nuint Vram, Ram, Shared; public long Luid; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] struct MemInfo { public ulong Budget, Usage, Available, Reserved; }
    static nint* Table(nint p) => *(nint**)p;
    static void Release(nint p) { if (p != 0) ((delegate* unmanaged<nint, uint>)Table(p)[2])(p); }

    public static List<Adapter> Adapters()
    {
        var list = new List<Adapter>(); nint factory = 0;
        var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        if (CreateDXGIFactory1(&iid, &factory) != 0) return list;
        try
        {
            for (uint i = 0; i < 32; i++)
            {
                nint a = 0;
                if (((delegate* unmanaged<nint, uint, nint*, int>)Table(factory)[12])(factory, i, &a) != 0) break;
                try
                {
                    Desc1 d; if (((delegate* unmanaged<nint, Desc1*, int>)Table(a)[10])(a, &d) != 0) continue;
                    var screens = 0;
                    for (uint o = 0; o < 16; o++) { nint x = 0; if (((delegate* unmanaged<nint, uint, nint*, int>)Table(a)[7])(a, o, &x) != 0) break; Release(x); screens++; }
                    long? limit = null; nint a3 = 0; var iid3 = new Guid("645967a4-1392-4310-a798-8053ce3e93fd");
                    if (((delegate* unmanaged<nint, Guid*, nint*, int>)Table(a)[0])(a, &iid3, &a3) == 0)
                    {
                        MemInfo m; if (((delegate* unmanaged<nint, uint, int, MemInfo*, int>)Table(a3)[14])(a3, 0, 0, &m) == 0) limit = (long)(m.Budget >> 20);
                        Release(a3);
                    }
                    list.Add(new(new string(d.Name).Trim(), d.Vendor, d.Luid, d.Vram / 1048576.0, screens, (d.Flags & 2) != 0, limit));
                }
                finally { Release(a); }
            }
        }
        finally { Release(factory); }
        return list;
    }

    // ---- GPU scheduling
    [StructLayout(LayoutKind.Sequential)] struct OpenLuid { public long Luid; public uint Handle; }
    [StructLayout(LayoutKind.Sequential)] struct QueryInfo { public uint Handle; public int Type; public void* Data; public uint Size; }
    [LibraryImport("gdi32.dll")] private static partial int D3DKMTOpenAdapterFromLuid(OpenLuid* a);
    [LibraryImport("gdi32.dll")] private static partial int D3DKMTQueryAdapterInfo(QueryInfo* a);
    [LibraryImport("gdi32.dll")] private static partial int D3DKMTCloseAdapter(uint* h);
    public static Hags GpuScheduling(long luid)
    {
        var o = new OpenLuid { Luid = luid };
        if (D3DKMTOpenAdapterFromLuid(&o) != 0) return Hags.Unknown;
        uint caps = 0; var q = new QueryInfo { Handle = o.Handle, Type = 70, Data = &caps, Size = 4 };
        var ok = D3DKMTQueryAdapterInfo(&q) == 0; D3DKMTCloseAdapter(&o.Handle);
        return !ok ? Hags.Unknown : (caps & 1) == 0 ? Hags.NotSupported : (caps & 2) != 0 ? Hags.On : Hags.Off;
    }

    // ---- performance counters
    [LibraryImport("pdh.dll")] internal static partial int PdhOpenQueryW(nint source, nint user, out nint query);
    [LibraryImport("pdh.dll", StringMarshalling = StringMarshalling.Utf16)] internal static partial int PdhAddEnglishCounterW(nint query, string path, nint user, out nint counter);
    [LibraryImport("pdh.dll")] internal static partial int PdhCollectQueryData(nint query);
    [LibraryImport("pdh.dll")] internal static partial int PdhGetFormattedCounterArrayW(nint counter, uint format, ref uint size, out uint count, void* items);
    [LibraryImport("pdh.dll")] internal static partial int PdhCloseQuery(nint query);
    [StructLayout(LayoutKind.Sequential)] internal struct PdhItem { public char* Name; public uint Status; public long Value; }

    // ---- processes and windows
    [LibraryImport("kernel32.dll", SetLastError = true)] internal static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static partial bool CloseHandle(nint h);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool QueryFullProcessImageNameW(nint h, uint flags, char* name, ref uint size);
    [LibraryImport("kernel32.dll")] private static partial int GetPackageFullName(nint h, ref uint size, char* name);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetProcessTimes(nint h, out long created, out long exit, out long kernel, out long user);
    [LibraryImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool TerminateProcess(nint h, uint code);
    [LibraryImport("advapi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool OpenProcessToken(nint h, uint access, out nint token);
    [LibraryImport("advapi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetTokenInformation(nint token, int cls, void* data, uint size, out uint used);
    const uint Limited = 0x1000, Terminate = 1;

    public readonly record struct ProcessId(int Pid, long Started);
    internal static (string? Path, long Started, string? Package, bool? Elevated) Describe(int pid)
    {
        var h = OpenProcess(Limited, false, pid); if (h == 0) return default;
        try
        {
            var buf = stackalloc char[1024]; uint n = 1024;
            var path = QueryFullProcessImageNameW(h, 0, buf, ref n) ? new string(buf, 0, (int)n) : null;
            GetProcessTimes(h, out var started, out _, out _, out _);
            n = 1024; var pkg = GetPackageFullName(h, ref n, buf) == 0 && n > 1 ? new string(buf, 0, (int)n - 1) : null;
            bool? up = null;
            if (OpenProcessToken(h, 8, out var tok)) { int e = 0; if (GetTokenInformation(tok, 20, &e, 4, out _)) up = e != 0; CloseHandle(tok); }
            return (path, started, pkg, up);
        }
        finally { CloseHandle(h); }
    }
    internal static bool StillThere(ProcessId p) { var h = OpenProcess(Limited, false, p.Pid); if (h == 0) return false; try { return GetProcessTimes(h, out var s, out var exit, out _, out _) && s == p.Started && exit == 0; } finally { CloseHandle(h); } }
    /// <summary>Ends one process, only if it is still the same one.</summary>
    internal static bool End(ProcessId p) { var h = OpenProcess(Limited | Terminate, false, p.Pid); if (h == 0) return false; try { return GetProcessTimes(h, out var s, out _, out _, out _) && s == p.Started && TerminateProcess(h, 1); } finally { CloseHandle(h); } }

    [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct MonInfo { public int Size; public Rect Monitor, Work; public uint Flags; }
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool EnumWindows(delegate* unmanaged<nint, nint, int> f, nint p);
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint h, out int pid);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindowVisible(nint h);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetWindowRect(nint h, out Rect r);
    [LibraryImport("user32.dll")] private static partial nint MonitorFromWindow(nint h, uint f);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetMonitorInfoW(nint m, ref MonInfo i);
    [LibraryImport("user32.dll")] private static partial nint GetWindow(nint h, uint cmd);
    [LibraryImport("user32.dll")] private static partial nint GetWindowLongPtrW(nint h, int i);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool PostMessageW(nint h, uint m, nint w, nint l);
    [LibraryImport("dwmapi.dll")] private static partial int DwmGetWindowAttribute(nint h, uint a, out int v, uint size);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial int GetClassNameW(nint h, char* name, int n);

    public readonly record struct AppWindow(nint Handle, int Pid, bool FillsScreen);
    [ThreadStatic] static List<nint>? _found;
    [UnmanagedCallersOnly] static int Collect(nint h, nint p) { _found!.Add(h); return 1; }
    /// <summary>Normal windows a person would see on the taskbar.</summary>
    public static List<AppWindow> Windows()
    {
        _found = []; EnumWindows(&Collect, 0); var r = new List<AppWindow>();
        foreach (var h in _found)
        {
            if (!IsWindowVisible(h) || GetWindow(h, 4) != 0) continue;
            var style = (long)GetWindowLongPtrW(h, -20);
            if ((style & 0x80) != 0 || (style & 0x08000000) != 0) continue;                         // tool windows, never-active windows (overlays)
            if (DwmGetWindowAttribute(h, 14, out var cloaked, 4) == 0 && cloaked != 0) continue;      // hidden by Windows
            GetWindowThreadProcessId(h, out var pid); GetWindowRect(h, out var w);
            if (w.R - w.L < 2 || w.B - w.T < 2) continue;
            var m = new MonInfo { Size = sizeof(MonInfo) }; GetMonitorInfoW(MonitorFromWindow(h, 2), ref m);
            var caption = ((long)GetWindowLongPtrW(h, -16) & 0xC00000) == 0xC00000;
            r.Add(new(h, pid, !caption && w.L <= m.Monitor.L && w.T <= m.Monitor.T && w.R >= m.Monitor.R && w.B >= m.Monitor.B));
        }
        return r;
    }
    /// <summary>The same as clicking the X.</summary>
    internal static void AskToClose(nint h) => PostMessageW(h, 0x10, 0, 0);
}

public enum Hags { Unknown, NotSupported, Off, On }
public sealed record Adapter(string Name, uint Vendor, long Luid, double MemoryMB, int Screens, bool Software, long? LimitMB)
{
    public bool IsNvidia => Vendor == 0x10DE; public bool IsAmd => Vendor == 0x1002; public bool IsIntel => Vendor == 0x8086;
    /// <summary>"NVIDIA GeForce RTX 4060 Laptop GPU" becomes "GeForce RTX 4060 Laptop".</summary>
    public string ShortName { get { var n = Name.Replace("(R)", "").Replace("(TM)", "").Replace("NVIDIA ", "").Replace("AMD ", "").Trim(); return n.EndsWith(" GPU") ? n[..^4] : n; } }
    /// <summary>4, 6, 8, 10, 12...: what is printed on the box.</summary>
    public int BoxGB => (int)Math.Round(MemoryMB / 1024);
    /// <summary>The card with memory of its own. Built-in graphics only borrow normal memory.</summary>
    public static Adapter? Main(IEnumerable<Adapter> all) => all.Where(a => !a.Software && a.MemoryMB >= 1024).OrderByDescending(a => a.MemoryMB).FirstOrDefault();
    public static Adapter? Second(IEnumerable<Adapter> all, Adapter main) => all.FirstOrDefault(a => !a.Software && a.Luid != main.Luid && a.MemoryMB < 1024 && (a.IsIntel || a.IsAmd));
}
