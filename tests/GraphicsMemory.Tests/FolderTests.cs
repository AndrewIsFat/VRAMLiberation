using System.Security.AccessControl; using System.Security.Principal; using GraphicsMemory.Core;
namespace GraphicsMemory.Tests;

[TestClass] public class FolderTests
{
    [TestMethod] public void AFolderMadeByAnyoneElseIsRefused()
    {
        var d = Path.Combine(Path.GetTempPath(), "gm-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d);
        try { Assert.IsFalse(FolderGuard.IsSafe(d)); Assert.IsFalse(FolderGuard.Prepare(d)); } finally { Directory.Delete(d, true); }
        Assert.IsFalse(FolderGuard.IsSafe(d));
    }
    [TestMethod] public void OurRulesAreSafeAndOneExtraWriterIsNot()
    {
        var s = FolderGuard.Rules(); Assert.IsTrue(FolderGuard.IsSafe(s));
        s.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), FileSystemRights.CreateFiles, AccessControlType.Allow)); Assert.IsFalse(FolderGuard.IsSafe(s));
        s = FolderGuard.Rules(); s.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null)); Assert.IsFalse(FolderGuard.IsSafe(s));
    }
}
