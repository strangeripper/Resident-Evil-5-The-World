using System.Text.Json;
using System.Text.Json.Serialization;
using RE5Editor.Core.Build;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Game;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Project;

/// <summary>
/// One mod made of many maps (.re5mod): the mod's name and details plus one <see cref="EditorProject"/> per edited map.
/// Opening a map in a workspace applies its saved edits; leaving it stores them back. Build and package cover every map.
/// </summary>
public sealed class ModWorkspace
{
    public const int CurrentSchemaVersion = 1;
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string Name { get; set; } = "My RE5 mod";
    public string Author { get; set; } = "";
    public string Version { get; set; } = "1.0";
    public string Description { get; set; } = "";
    public string GameRoot { get; set; } = "";
    /// <summary>Edited maps, by map id (s114, s400…).</summary>
    public SortedDictionary<string, EditorProject> Maps { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>The maps this mod works on, shown in the side list. Empty = the whole game.</summary>
    public List<string> MapList { get; set; } = [];
    public List<HistoryEntry> History { get; set; } = [];

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static ModWorkspace Load(string path)
    {
        var w = JsonSerializer.Deserialize<ModWorkspace>(File.ReadAllText(path), Json) ?? throw new InvalidDataException("Mod file is empty.");
        if (w.SchemaVersion > CurrentSchemaVersion) throw new InvalidDataException($"Mod file schema {w.SchemaVersion} is newer than this editor supports.");
        w.Maps = new SortedDictionary<string, EditorProject>(w.Maps.ToDictionary(k => k.Key, v => EditorProject.Migrate(v.Value)), StringComparer.OrdinalIgnoreCase);
        return w;
    }

    public void Save(string path)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>True when the project changes nothing.</summary>
    public static bool IsEmpty(EditorProject p) =>
        p.Added.Count == 0 && p.Overrides.Count == 0 && p.Groups.Count == 0 && p.Areas.Count == 0 && p.Kills.Count == 0 && p.Starts.Count == 0 && p.Lighting is null;

    /// <summary>Stores the edits of an open map (drops the map when it has none).</summary>
    public void Capture(StageDocument stage, string editorVersion, GameInstall? game)
    {
        var p = Maps.TryGetValue(stage.StageId, out var old) ? old : new EditorProject();
        p.EditorVersion = editorVersion;
        p.StageId = stage.StageId;
        p.SourceArchiveName = Path.GetFileName(stage.ArchivePath);
        p.SourceArchiveSha256 = stage.ArchiveSha256;
        p.SourceArchiveLength = new FileInfo(stage.ArchivePath).Length;
        p.GameRoot = game?.Root ?? GameRoot;
        p.CaptureFrom(stage);
        if (IsEmpty(p)) Maps.Remove(stage.StageId); else Maps[stage.StageId] = p;
    }

    /// <summary>Opens a map from the game with this mod's edits applied. Problems (edits that no longer fit) are returned.</summary>
    public StageDocument OpenMap(GameInstall game, string stageId, out List<string> problems)
    {
        var st = StageDocument.Open(game.StageArchive(stageId), stageId);
        problems = Maps.TryGetValue(stageId, out var p) ? p.ApplyTo(st) : [];
        return st;
    }

    /// <summary>
    /// Builds every edited map into <paramref name="outputRoot"/> and verifies each. Returns the archives to install or package
    /// (map, Sub and CoreResource files), or the problems that stopped it. CoreResource (start points) can come from one map only.
    /// </summary>
    public (List<(string Name, string Path)> Archives, List<string> Report, bool Success) BuildAll(GameInstall game, string outputRoot, Action<string>? progress = null)
    {
        var archives = new List<(string, string)>();
        var report = new List<string>();
        var startMaps = Maps.Values.Where(p => p.Starts.Count > 0).Select(p => p.StageId).ToList();
        if (startMaps.Count > 1)
            return ([], [$"Start points are edited on {string.Join(", ", startMaps)}; they all live in one game file (CoreResource.arc), so only one map per mod can change them for now."], false);
        foreach (var (id, _) in Maps)
        {
            progress?.Invoke(id);
            var st = OpenMap(game, id, out var problems);
            foreach (var pr in problems) report.Add($"{id}: {pr}");
            var r = ModBuilder.Build(st, Path.Combine(outputRoot, id), game.Contains);
            report.Add($"{id}: {(r.Success ? "build verified" : "BUILD FAILED")}, {r.ModifiedEntries.Count} entries changed");
            if (!r.Success) { report.Add(r.Report); return (archives, report, false); }
            archives.Add((id + ".arc", r.OutputArchive));
            if (r.SubArchive is not null) archives.Add((StageDocument.SubArchiveName(id), r.SubArchive));
            if (r.CoreArchive is not null) archives.Add((PlayerStartSet.ArchiveName, r.CoreArchive));
        }
        return (archives, report, true);
    }

    /// <summary>
    /// A change applied to many maps at once ("whole-game tools"): opens each map with the mod's edits, applies
    /// <paramref name="change"/> (which returns a short summary, or null when it changed nothing), and stores the result.
    /// </summary>
    public List<string> ApplyToMaps(GameInstall game, IEnumerable<string> stageIds, string editorVersion, Func<StageDocument, string?> change, Action<string>? progress = null)
    {
        var log = new List<string>();
        foreach (var id in stageIds)
        {
            progress?.Invoke(id);
            var st = OpenMap(game, id, out _);
            string? what = change(st);
            if (what is null) continue;
            Capture(st, editorVersion, game);
            log.Add($"{id}: {what}");
        }
        History.Add(new HistoryEntry { UtcTime = DateTime.UtcNow, Action = $"Applied to {log.Count} maps" });
        return log;
    }

    // ---------------------------------------------------------------- whole-game tools

    /// <summary>Multiplies the health of every enemy that has a health value (rounded, at least 1).</summary>
    public static string? ScaleEnemyHealth(StageDocument st, double factor)
    {
        var groups = st.Entities.Where(e => e.Kind == EntityKind.Enemy && e.Info.GetInteger("mLife") is > 0)
                                .GroupBy(e => Math.Max(1, (long)Math.Round(e.Info.GetInteger("mLife")!.Value * factor))).ToList();
        if (groups.Count == 0) return null;
        int n = 0;
        foreach (var g in groups) { new SetFieldCommand(g.ToArray(), "mLife", g.Key.ToString()).Do(); n += g.Count(); }
        return $"{n} enemies, health ×{factor:0.##}";
    }
}
