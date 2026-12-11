using System.Security.Cryptography;
using RE5Editor.Core.Arc;

namespace RE5Editor.Core.Analysis;

/// <summary>
/// Compares other mods' copies of a stage archive with the original game archive, resource by resource (decompressed
/// content, SHA-256), and reports which resources each mod changes, adds or removes, and where they overlap with each
/// other or with the current project. Only reads the files; nothing is merged or written.
/// </summary>
public static class ModConflicts
{
    public enum Change { Modified, Added, Removed }

    public sealed record ModChange(string Mod, string Resource, Change Kind);

    public sealed record Report(
        IReadOnlyList<ModChange> Changes,
        /// <summary>Resource → mods (and "this project") that change it, only where two or more do.</summary>
        IReadOnlyDictionary<string, IReadOnlyList<string>> Conflicts,
        IReadOnlyList<string> Skipped);

    public const string ThisProject = "this project";

    /// <param name="original">The unmodified game archive.</param>
    /// <param name="mods">(name, path) of each mod's version of the same archive.</param>
    /// <param name="projectResources">Entry keys (path|type) the current project changes; may be empty.</param>
    public static Report Compare(ArcArchive original, IEnumerable<(string Name, string Path)> mods, IEnumerable<string> projectResources)
    {
        var baseHashes = Hashes(original);
        var changes = new List<ModChange>();
        var skipped = new List<string>();
        foreach (var (name, path) in mods)
        {
            ArcArchive arc;
            try { arc = ArcArchive.Open(path); }
            catch (Exception ex) when (ex is ArcFormatException or InvalidDataException or IOException or UnauthorizedAccessException)
            { skipped.Add($"{name}: {ex.Message}"); continue; }
            var h = Hashes(arc);
            foreach (var (key, hash) in h)
                if (!baseHashes.TryGetValue(key, out var b)) changes.Add(new(name, key, Change.Added));
                else if (b != hash) changes.Add(new(name, key, Change.Modified));
            foreach (var key in baseHashes.Keys.Where(k => !h.ContainsKey(k)))
                changes.Add(new(name, key, Change.Removed));
        }
        var touched = changes.GroupBy(c => c.Resource).ToDictionary(g => g.Key, g => g.Select(c => c.Mod).Distinct().ToList());
        foreach (var key in projectResources)
            (touched.TryGetValue(key, out var l) ? l : touched[key] = []).Add(ThisProject);
        var conflicts = touched.Where(kv => kv.Value.Count > 1).OrderBy(kv => kv.Key)
                               .ToDictionary(kv => kv.Key, kv => (IReadOnlyList<string>)kv.Value);
        return new Report(changes, conflicts, skipped);
    }

    private static Dictionary<string, string> Hashes(ArcArchive arc)
    {
        var d = new Dictionary<string, string>();
        foreach (var e in arc.Entries) d[e.Key] = Convert.ToHexString(SHA256.HashData(arc.Extract(e)));
        return d;
    }

    /// <summary>Plain-text summary for the UI and CLI.</summary>
    public static string Format(Report r)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var g in r.Changes.GroupBy(c => c.Mod))
        {
            sb.AppendLine($"{g.Key}: {g.Count(c => c.Kind == Change.Modified)} changed, {g.Count(c => c.Kind == Change.Added)} added, {g.Count(c => c.Kind == Change.Removed)} removed");
            foreach (var c in g.Take(40)) sb.AppendLine($"    {c.Kind,-8} {c.Resource}");
            if (g.Count() > 40) sb.AppendLine($"    … {g.Count() - 40} more");
        }
        sb.AppendLine();
        if (r.Conflicts.Count == 0) sb.AppendLine("No conflicts: no resource is changed by more than one of these.");
        else
        {
            sb.AppendLine($"CONFLICTS ({r.Conflicts.Count}): only one version of each of these resources can be in the game.");
            foreach (var (res, who) in r.Conflicts) sb.AppendLine($"    {res}: {string.Join(", ", who)}");
        }
        foreach (var s in r.Skipped) sb.AppendLine($"Skipped {s}");
        return sb.ToString();
    }
}
