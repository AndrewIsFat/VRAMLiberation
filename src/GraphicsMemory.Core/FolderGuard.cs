using System.Security.AccessControl;
using System.Security.Principal;
namespace GraphicsMemory.Core;

/// <summary>Keeps the backup folder writable by administrators only, so an undo can be trusted.</summary>
public static class FolderGuard
{
    static readonly SecurityIdentifier Admins = new(WellKnownSidType.BuiltinAdministratorsSid, null), Sys = new(WellKnownSidType.LocalSystemSid, null), Users = new(WellKnownSidType.BuiltinUsersSid, null);
    const FileSystemRights Writes = FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.WriteAttributes | FileSystemRights.WriteExtendedAttributes | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    public static DirectorySecurity Rules()
    {
        var s = new DirectorySecurity(); s.SetAccessRuleProtection(true, false); s.SetOwner(Admins);
        const InheritanceFlags all = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        s.AddAccessRule(new(Admins, FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow));
        s.AddAccessRule(new(Sys, FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow));
        s.AddAccessRule(new(Users, FileSystemRights.ReadAndExecute, all, PropagationFlags.None, AccessControlType.Allow));
        return s;
    }
    /// <summary>Makes the folder if needed. False if somebody else made it or can change it.</summary>
    public static bool Prepare(string folder)
    {
        try { if (!Directory.Exists(folder)) FileSystemAclExtensions.Create(new DirectoryInfo(folder), Rules()); return IsSafe(folder); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) { return false; }
    }
    public static bool IsSafe(string folder)
    {
        var d = new DirectoryInfo(folder);
        if (!d.Exists || (d.Attributes & FileAttributes.ReparsePoint) != 0) return false;
        return IsSafe(d.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner));
    }
    internal static bool IsSafe(DirectorySecurity s)
    {
        if (s.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier o || o != Admins && o != Sys) return false;
        foreach (FileSystemAccessRule r in s.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            if (r.AccessControlType == AccessControlType.Allow && (r.FileSystemRights & Writes) != 0 && !r.IdentityReference.Equals(Admins) && !r.IdentityReference.Equals(Sys)) return false;
        return true;
    }
}
