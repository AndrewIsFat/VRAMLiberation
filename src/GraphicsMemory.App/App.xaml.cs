using Microsoft.UI.Xaml;
namespace GraphicsMemory.App;

public partial class App : Application
{
    public static MainWindow Window { get; private set; } = null!;
    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => { Log.Write(e.Exception); };
    }
    static Mutex? _one;
    /// <summary>A second start brings the open window to the front instead.</summary>
    static bool First()
    {
        _one = new Mutex(true, @"Local\GraphicsMemory.App", out var mine); if (mine) return true;
        for (var i = 0; i < 25; i++, Thread.Sleep(200))   // the first window may still be starting
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("GraphicsMemory")) if (p.Id != Environment.ProcessId && p.MainWindowHandle != 0) { if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle, 9); SetForegroundWindow(p.MainWindowHandle); return false; }
        return true;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(nint h, int n);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(nint h);
    protected override void OnLaunched(LaunchActivatedEventArgs e)
    {
        var a = Options.Parse(Environment.GetCommandLineArgs().Skip(1).ToArray());
        if (a.Example is null && !First()) { Environment.Exit(0); return; }
        AppState.Start(a); Window = new MainWindow(a); Window.Activate();
    }
}

/// <summary>For trying the app out: --example 8gb --page apps --theme light --dialog release. Examples never change anything.</summary>
public sealed record Options(string? Example, string Page, string? Theme, string? Dialog, string? Custom)
{
    public static Options Parse(string[] a)
    {
        string? Get(string n) { var i = Array.IndexOf(a, "--" + n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        return new(Get("example"), Get("page") ?? "home", Get("theme"), Get("dialog"), Get("custom"));
    }
}

/// <summary>One small text file in the app's own data folder, without names of the PC or the user.</summary>
static class Log
{
    public static void Write(Exception e)
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder); var f = Path.Combine(Settings.Folder, "errors.txt");
            if (File.Exists(f) && new FileInfo(f).Length > 200_000) File.Delete(f);
            var text = e.ToString().Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%", StringComparison.OrdinalIgnoreCase).Replace(Environment.MachineName, "PC", StringComparison.OrdinalIgnoreCase).Replace(Environment.UserName, "user", StringComparison.OrdinalIgnoreCase);
            File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}\r\n\r\n");
        }
        catch (Exception) { }
    }
}
