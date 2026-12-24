using System.Text.Json;
using System.Text.Json.Serialization;
using GraphicsMemory.Core;
namespace GraphicsMemory.App;

public sealed record GpuMove(string Name, string Path, int? Before, DateTime Time);

/// <summary>What the app remembers for this user on this PC.</summary>
public sealed class Settings
{
    public Dictionary<string, Choice> Choices { get; set; } = [];
    public List<GpuMove> Moves { get; set; } = [];
    public HagsUsage Hags { get; set; } = new();
    /// <summary>The change whose result was already shown and closed.</summary>
    public string? SeenCheck { get; set; }

    [JsonIgnore] public bool ReadOnly { get; init; }
    public static string Folder => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GraphicsMemory");
    static string File_ => System.IO.Path.Combine(Folder, "settings.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public static Settings Load() { try { if (File.Exists(File_)) return JsonSerializer.Deserialize<Settings>(File.ReadAllText(File_), Json) ?? new(); } catch (Exception e) { Log.Write(e); } return new(); }
    public void Save()
    {
        if (ReadOnly) return;
        try { Directory.CreateDirectory(Folder); var t = File_ + ".tmp"; File.WriteAllText(t, JsonSerializer.Serialize(this, Json)); File.Move(t, File_, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); }
    }
}
