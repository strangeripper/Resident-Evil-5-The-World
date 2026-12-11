using System.Text.Json;

namespace RE5Editor.App;

/// <summary>Per-user settings and workspace layout, stored under %LOCALAPPDATA%\RE5StageEditor.</summary>
internal sealed class AppSettings
{
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RE5StageEditor");
    private static string FilePath => Path.Combine(Folder, "settings.json");
    public static string AutosavePath => Path.Combine(Folder, "autosave.re5proj");
    public static string BackupFolder => BackupFolderOverride ?? Path.Combine(Folder, "Backups");
    /// <summary>App self-checks only: keep backups and install history in a scratch folder.</summary>
    public static string? BackupFolderOverride { get; set; }

    public string? GameRoot { get; set; }
    public List<string> RecentProjects { get; set; } = [];
    public string? BuildRoot { get; set; }
    public int LeftWidth { get; set; } = 280;
    public int RightWidth { get; set; } = 320;
    public int BottomHeight { get; set; } = 200;
    public int[]? WindowBounds { get; set; }
    public bool Maximized { get; set; } = true;
    public float CameraSpeed { get; set; } = 800f;
    public bool CleanExit { get; set; } = true;
    /// <summary>"{stage}:{n}" → camera state (see StageViewport.CameraState).</summary>
    public Dictionary<string, float[]> CameraBookmarks { get; set; } = [];
    /// <summary>Enemy still pose (motion slot), null = bind pose.</summary>
    public int? PoseMotion { get; set; } = 0;
    /// <summary>Menu command key → shortcut (Keys enum text, "None" = removed); only changes from the defaults.</summary>
    public Dictionary<string, string> Shortcuts { get; set; } = [];
    /// <summary>Names the user gave enemy types in the enemy catalogue (unit class → name).</summary>
    public Dictionary<string, string> EnemyNames { get; set; } = [];
    /// <summary>Names the user gave item types in the item catalogue.</summary>
    public Dictionary<string, string> ItemNames { get; set; } = [];
    /// <summary>Names the user gave prop types in the prop catalogue.</summary>
    public Dictionary<string, string> PropNames { get; set; } = [];
    /// <summary>Catalogue adds go into every Mercenaries mode of the map (Mercenaries, No Mercy, Reunion), not only the one shown.</summary>
    public bool AddToAllModes { get; set; } = true;
    public bool GameLighting { get; set; } = true;
    public float Brightness { get; set; } = 1f;
    public bool SeeThroughWalls { get; set; }
    public bool KeepOnGround { get; set; } = true;
    public bool ShowWelcome { get; set; } = true;
    public bool ShowHelpers { get; set; }
    public bool AdvancedMode { get; set; }

    public string EffectiveBuildRoot =>
        BuildRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Resident Evil 5 The World", "Builds");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Write($"Settings could not be read ({ex.Message}); defaults used.");
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"Settings could not be saved: {ex.Message}");
        }
    }

    public void AddRecent(string path)
    {
        RecentProjects.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentProjects.Insert(0, path);
        if (RecentProjects.Count > 10) RecentProjects.RemoveRange(10, RecentProjects.Count - 10);
    }
}

internal static class Log
{
    public static event Action<string>? Message;
    private static readonly List<string> Pending = [];

    /// <summary>Show technical lines (file names, hashes, counts) in Messages; Advanced Mode and self-checks turn it on.</summary>
    public static bool ShowDetails { get; set; }

    /// <summary>A technical line: always kept for the problem report, shown only when <see cref="ShowDetails"/>.</summary>
    public static void Detail(string text)
    {
        if (ShowDetails) { Write(text); return; }
        ProblemReport.Note($"[{DateTime.Now:HH:mm:ss}] {text}");
    }

    public static void Write(string text)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {text}";
        ProblemReport.Note(line);
        if (Message is null) Pending.Add(line); else Message(line);
    }

    public static IEnumerable<string> Drain()
    {
        var copy = Pending.ToList();
        Pending.Clear();
        return copy;
    }
}
