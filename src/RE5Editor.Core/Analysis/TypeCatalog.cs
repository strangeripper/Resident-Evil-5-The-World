using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Analysis;

/// <summary>
/// Every unit type placed in one variant of a stage, with counts (placed, at start, in spawn groups, brought in by a
/// kill trigger). Feeds the type browser.
/// </summary>
public static class TypeCatalog
{
    public sealed record Entry(string UnitClass, EntityKind Kind, string? Name, int Placed, int AtStart, int InGroups, int Bosses, int Modified);

    /// <summary>
    /// Names of unit types, only where seen in game while testing this editor (no guesses):
    /// uEm10 town majini (M1/M2), uEm21 megaphone majini (M3b), uEm20 Executioner (M8, the kill-count boss on s400).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> KnownNames = new Dictionary<string, string>
    {
        ["uEm10"] = "Majini (town)",
        ["uEm21"] = "Majini with megaphone",
        ["uEm20"] = "Executioner",
    };

    public static IReadOnlyList<Entry> Build(StageDocument stage, string variant)
    {
        var bosses = stage.KillTriggers.Where(k => k.Variant == variant).SelectMany(stage.SpawnedBy).ToHashSet();
        var inGroups = stage.SpawnGroups.Where(g => g.Variant == variant).SelectMany(stage.StockEntities).ToHashSet();
        return stage.Entities.Where(e => e.Variant == variant)
            .GroupBy(e => (e.UnitClass, e.Kind))
            .Select(g => new Entry(g.Key.UnitClass, g.Key.Kind, KnownNames.GetValueOrDefault(g.Key.UnitClass),
                g.Count(), g.Count(e => e.SpawnsAtStart), g.Count(inGroups.Contains), g.Count(bosses.Contains), g.Count(e => e.IsModified)))
            .OrderBy(e => e.Kind).ThenByDescending(e => e.Placed).ThenBy(e => e.UnitClass, StringComparer.Ordinal)
            .ToList();
    }
}
