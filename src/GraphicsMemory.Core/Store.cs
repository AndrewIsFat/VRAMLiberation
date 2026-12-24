using Windows.ApplicationModel;
using Windows.Management.Deployment;
namespace GraphicsMemory.Core;

/// <summary>Real names of Store apps, for the current user only (no admin rights needed).</summary>
public static class StoreNames
{
    static readonly PackageManager Manager = new();
    public static (string Name, bool WindowsPart)? Find(string fullName)
    {
        try { return Manager.FindPackageForUser("", fullName) is { } p && !string.IsNullOrWhiteSpace(p.DisplayName) ? (p.DisplayName, p.SignatureKind == PackageSignatureKind.System) : null; }
        catch (Exception) { return null; }
    }
}
