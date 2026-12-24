using System.Management;
using GraphicsMemory.Core;
namespace GraphicsMemory.Helper;

/// <summary>Asks Windows for a restore point and then looks whether a new one is really there.</summary>
sealed class WindowsRestorePoints : IRestorePoints
{
    const int ModifySettings = 12, BeginChange = 100, ServiceDisabled = 1058;
    static readonly ManagementScope Scope = new(@"\\.\root\default");

    public RestorePoint Create(string description)
    {
        try
        {
            Scope.Connect(); var before = Newest();
            using var c = new ManagementClass(Scope, new ManagementPath("SystemRestore"), null); using var p = c.GetMethodParameters("CreateRestorePoint");
            p["Description"] = description; p["RestorePointType"] = ModifySettings; p["EventType"] = BeginChange;
            using var r = c.InvokeMethod("CreateRestorePoint", p, null);
            var code = Convert.ToInt64(r["ReturnValue"]);
            if (code == ServiceDisabled) return new(RestoreOutcome.Off);
            // Windows says "fine" even when it skipped it, so only a new entry in the list counts
            for (var i = 0; i < 20; i++)
            {
                if (Newest() is { } now && now.Number > (before?.Number ?? 0) && now.Text == description) return new(RestoreOutcome.Created, now.Number, now.Time);
                if (code != 0) break;
                Thread.Sleep(500);
            }
            return before is { } b && DateTime.Now - b.Time < TimeSpan.FromHours(24) ? new(RestoreOutcome.OnePerDay, b.Number, b.Time) : new(code == 0 && before is null ? RestoreOutcome.Off : RestoreOutcome.Failed);
        }
        catch (Exception e) when (e is ManagementException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { return new(RestoreOutcome.Failed); }
    }

    static (long Number, string Text, DateTime Time)? Newest()
    {
        using var s = new ManagementObjectSearcher(Scope, new ObjectQuery("SELECT SequenceNumber, Description, CreationTime FROM SystemRestore"));
        (long, string, DateTime)? best = null;
        foreach (var o in s.Get()) using (o)
        {
            var n = Convert.ToInt64(o["SequenceNumber"]);
            if (best is null || n > best.Value.Item1) best = (n, o["Description"] as string ?? "", ManagementDateTimeConverter.ToDateTime((string)o["CreationTime"]));
        }
        return best;
    }
}
