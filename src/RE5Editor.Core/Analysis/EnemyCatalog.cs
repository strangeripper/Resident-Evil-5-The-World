using System.Text.RegularExpressions;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Analysis;

/// <summary>
/// Every enemy / character archive in the game (nativePC_MT\Image\Archive\uEm*.arc) for the enemy catalogue. Archives that
/// hold no character model (effects: uEm10Eff …) are left out. Model, skins and preview come from <see cref="UnitModelLibrary"/>.
/// </summary>
public static class EnemyCatalog
{
    public enum Group { OnThisMap, BossOnThisMap, Addable, NewKind, Other }

    public sealed record Entry(string UnitClass, string Name, Group Group, int OnMap, bool NameKnown);

    /// <summary>Unit classes of all uEm*.arc archives in <paramref name="archiveDir"/> (sorted).</summary>
    public static IReadOnlyList<string> UnitClasses(string archiveDir) =>
        Directory.Exists(archiveDir)
            ? Directory.GetFiles(archiveDir, "uEm*.arc").Select(Path.GetFileNameWithoutExtension).OfType<string>()
                       .Where(n => !n.EndsWith("Eff", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.OrdinalIgnoreCase).ToList()
            : [];

    /// <summary>
    /// Names checked three ways (2026-12-10, docs/RESEARCH.md "Enemy names"): the community archive lists
    /// (residentevilmodding.boards.net threads 769 and 3989, behavioural reference), the game's own figurine names in
    /// mes_item_e (Kipepeo, Bui kichwa, Adjule, Licker β, Reaper, Ndesu, Popokarimu, Uroboros Mkono/Aheri, Chainsaw/Gatling
    /// gun/Giant/Big man/Motorcycle Majini …), and the editor's own render of each model. Only types where all available
    /// sources agree are named; the rest stay unnamed (uEm0d, uEm0e, uEm43, uEm46, uEm63, uEm6d, uEm6f, uEm71, uEm87, uEm8c, uEm8e, uEmc*).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> ReferenceNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["uEm0b"] = "Bui kichwa (spider plaga)",
        ["uEm0c"] = "Kipepeo (flying plaga)",
        ["uEm11"] = "Majini (town, woman)",
        ["uEm12"] = "Majini (village)",
        ["uEm13"] = "Big man Majini",
        ["uEm14"] = "Majini (soldier)",
        ["uEm1d"] = "Townsman (not hostile, cutscene)",
        ["uEm1e"] = "Townswoman (not hostile, cutscene)",
        ["uEm22"] = "Chainsaw Majini",
        ["uEm23"] = "Gatling gun Majini",
        ["uEm24"] = "Giant Majini (village, with mace)",
        ["uEm26"] = "Executioner (prison, red hood)",
        ["uEm27"] = "Guardian of Insanity (Lost in Nightmares)",
        ["uEm27_orig"] = "Guardian of Insanity (Lost in Nightmares, original)",
        ["uEm30"] = "Adjule (dog)",
        ["uEm31"] = "Adjule (dog, second kind)",
        ["uEm32"] = "Licker β",
        ["uEm34"] = "Reaper",
        ["uEm3401"] = "Reaper (part)",
        ["uEm3402"] = "Reaper (part)",
        ["uEm3403"] = "Reaper (part)",
        ["uEm40"] = "Uroboros",
        ["uEm40Parts"] = "Uroboros (parts)",
        ["uEm40Dummy"] = "Uroboros (dummy)",
        ["uEm41"] = "Uroboros Mkono",
        ["uEm41Arm"] = "Uroboros Mkono (arm)",
        ["uEm41Core"] = "Uroboros Mkono (core)",
        ["uEm42"] = "Uroboros Aheri",
        ["uEm42Core"] = "Uroboros Aheri (core)",
        ["uEm42Slime"] = "Uroboros Aheri (slime)",
        ["uEm42Tentacle"] = "Uroboros Aheri (tentacle)",
        ["uEm44"] = "Popokarimu (giant bat)",
        ["uEm45"] = "Ndesu (giant)",
        ["uEm4501"] = "Ndesu (part)",
        ["uEm4502"] = "Ndesu (part)",
        ["uEm52"] = "Motorcycle Majini",
        ["uEm60"] = "Goat",
        ["uEm61"] = "Crow",
        ["uEm62"] = "Chicken",
        ["uEm65"] = "Snake",
        ["uEm66"] = "Crocodile",
        ["uEm6c"] = "Rat",
        ["uEm70"] = "Giant spider",
        ["uEm80"] = "Wesker",
        ["uEm81"] = "Wesker (coat)",
        ["uEm82"] = "Wesker (final battle)",
        ["uEm83"] = "Jill (brainwashed)",
        ["uEm84"] = "Jill (brainwashed, device showing)",
        ["uEm92"] = "Wife (same model as uEm92Wife)",
    };

    /// <summary>
    /// Display name: a name confirmed in game (<see cref="TypeCatalog.KnownNames"/>), then a name the user gave it, then the
    /// name in the archive file (uEm86Irving_1 → "Irving 1"), otherwise null.
    /// </summary>
    /// <summary>
    /// Types added as a new kind of record (a map with none of their kind) that worked in game: Chainsaw Majini and Reaper (M22).
    /// Other types can be added too and are labelled untested until a test shows them working.
    /// </summary>
    public static readonly IReadOnlySet<string> NewKindConfirmed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "uEm22", "uEm34",                                                     // M22
        "uEm0c", "uEm30", "uEm31", "uEm61", "uEm52", "uEm6f", "uEm6d", "uEm71", // M23a: "everything works fine" except the Licker
    };

    /// <summary>
    /// Story bosses added as a new kind: they appear and fight, but may glitch (Wesker) or crash the game (after Jill was killed),
    /// M23b. Left in for people who want to experiment, with a warning.
    /// </summary>
    public static readonly IReadOnlySet<string> NewKindUnstable = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    { "uEm40", "uEm44", "uEm45", "uEm80", "uEm81", "uEm82", "uEm83", "uEm84", "uEma2", "uEm3401" };

    /// <summary>Section text for a new-kind type in the Enemy Catalogue.</summary>
    public static string NewKindLabel(string unit) =>
        NewKindConfirmed.Contains(unit) ? "From other maps, new kind of record (works in game)"
        : NewKindUnstable.Contains(unit) ? "Story boss, new kind of record (unstable: may glitch or crash)"
        : "From other maps, new kind of record (not tested in game yet)";

    /// <summary>
    /// Types that cannot be added as a new kind. Snake (uEm65) and giant spider (uEm70): their set-info class holds nested
    /// objects, which the editor does not copy between files (newkind-scan, 2026-12-11). Licker β (uEm32): on Public Assembly it
    /// was all black, had no hit box and kept walking (M23a), so it cannot be killed.
    /// </summary>
    public static readonly IReadOnlySet<string> NewKindBlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "uEm65", "uEm70", "uEm32" };

    public static string? NameOf(string unitClass, IReadOnlyDictionary<string, string>? userNames = null)
    {
        if (TypeCatalog.KnownNames.TryGetValue(unitClass, out var k)) return k;
        if (userNames is not null && userNames.TryGetValue(unitClass, out var u) && !string.IsNullOrWhiteSpace(u)) return u;
        if (ReferenceNames.TryGetValue(unitClass, out var r)) return r;
        var m = Regex.Match(unitClass, @"^uEm[0-9a-f]{2}([A-Za-z].*)$", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Replace('_', ' ') : null;
    }

    public static IReadOnlyList<Entry> Build(IEnumerable<string> unitClasses, StageDocument? stage, string? variant,
                                             IReadOnlyDictionary<string, string>? userNames = null)
    {
        var onMap = stage is null || variant is null ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            : stage.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy && !e.IsAdded)
                   .GroupBy(e => e.UnitClass, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var bosses = stage is null || variant is null ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : stage.KillTriggers.Where(k => k.Variant == variant).SelectMany(stage.SpawnedBy).Select(e => e.UnitClass).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return unitClasses.Select(c =>
            {
                string? n = NameOf(c, userNames);
                var g = bosses.Contains(c) ? Group.BossOnThisMap : onMap.ContainsKey(c) ? Group.OnThisMap
                      : stage is not null && variant is not null && Editing.AddEnemyCommand.Donor(stage, variant, c) is not null ? Group.Addable
                      : stage is not null && variant is not null && Editing.AddEnemyCommand.CanImport(stage, variant, c) ? Group.NewKind : Group.Other;
                return new Entry(c, n ?? "(not named yet)", g, onMap.GetValueOrDefault(c), n is not null);
            })
            .OrderBy(e => e.Group).ThenBy(e => e.UnitClass, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
