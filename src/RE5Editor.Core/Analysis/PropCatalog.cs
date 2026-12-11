using System.Numerics;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Analysis;

/// <summary>
/// Prop Catalogue: object types the game places with cSetInfoInsModel on any stage (82 types, <see cref="EnemyTemplateLibrary.Hints"/>).
/// Names describe what the 3D model shows (catalogue renders, 2026-12-10) or come from the archive name (SteelBox, Truck …);
/// they are descriptions, not the game's own names.
/// </summary>
public static class PropCatalog
{
    public const string InfoClass = "cSetInfoInsModel";

    public static readonly IReadOnlyDictionary<string, string> Looks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["uEm99Civilian_corpse"] = "Corpse (civilian)", ["uOm0010"] = "Knife (lying)", ["uOm0011"] = "Crossbow-like weapon",
        ["uOm001c"] = "Rubble pile", ["uOm002c"] = "Raw meat", ["uOm002d"] = "Small sack", ["uOm002e"] = "Cloth bundle",
        ["uOm0031"] = "Bottle", ["uOm0034"] = "Body (standing pose)", ["uOm0034Dsp"] = "Body (lying)", ["uOm0100"] = "Time bonus (hourglass)",
        ["uOm0206"] = "Man in suit", ["uOm0823"] = "Wooden board", ["uOm0859"] = "Brick wall piece", ["uOm087a"] = "Clay pot",
        ["uOm087b"] = "Tall clay vase", ["uOm0886"] = "Red oil drum", ["uOm0888"] = "Radio", ["uOm0889"] = "Wooden crate",
        ["uOm088a"] = "Wooden chest", ["uOm088b"] = "Painted chest (low)", ["uOm088c"] = "Painted chest", ["uOm088d"] = "Metal plate",
        ["uOm0890"] = "Wooden barrel", ["uOm089b"] = "Box of junk", ["uOm08ba"] = "Gas cylinder", ["uOm08bd"] = "Crate (tall)",
        ["uOm08c0"] = "Tyre and machine part", ["uOm08c8"] = "Gas cylinders on a rack", ["uOm08d8"] = "Gas cylinder (large)",
        ["uOm08db"] = "Crossed poles", ["uOm08f0"] = "Steel plate", ["uOm08f1"] = "Steel plate (2)", ["uOm08f2"] = "Steel plate (3)",
        ["uOm08fa"] = "Round emblem", ["uOm090b_SteelBox"] = "Steel container", ["uOm0912_s119Tram"] = "Mine cart",
        ["uOm091d"] = "Road barrier", ["uOm092d"] = "Stone idol", ["uOm092e_LaserBlock"] = "Stone pillar",
        ["uOm0934"] = "Stacked drums", ["uOm0937"] = "Log", ["uOm1302Track"] = "Truck (blue)", ["uOm1303_Truck"] = "Truck (green)",
        ["uOm1304"] = "Humvee", ["uOm1306"] = "Armed vehicle", ["uOm1308"] = "Boat", ["uOm130f"] = "Aircraft", ["uOm1312"] = "Wheelchair",
        ["uOm1316"] = "Small vehicle", ["uOmf901"] = "Machine with warning stripes",
    };

    /// <summary>Props from other maps that loaded fine in Mercenaries (in-game test M17a, 2026-12-10).</summary>
    public static readonly IReadOnlySet<string> ConfirmedInGame = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "uOm090b_SteelBox", "uOm0889", "uOm08c8", "uOm091d", "uOm092d", "uOm1312" };

    /// <summary>
    /// Vehicles (uOm13xx: trucks, Humvee, boat, aircraft…). M17b (Humvee, green truck, boat) crashed the game at the start of
    /// the match, and the user saw a vehicle keep returning to the player's spot: they belong to scripted story scenes.
    /// Not offered for adding.
    /// </summary>
    /// The wheelchair (uOm1312) shares the uOm13 range but worked in M17a, so props confirmed in game are never blocked.
    public static bool CrashesGame(string unit) => unit.StartsWith("uOm13", StringComparison.OrdinalIgnoreCase) && !ConfirmedInGame.Contains(unit);

    public enum Status { OnThisMap, Confirmed, Untested, Crashes }

    public sealed record Entry(string UnitClass, string Name, bool OnThisMap, int OnMap, bool NameKnown, string? FromStage)
    {
        public Status Status => OnThisMap ? Status.OnThisMap : CrashesGame(UnitClass) ? Status.Crashes
                                : ConfirmedInGame.Contains(UnitClass) ? Status.Confirmed : Status.Untested;
    }

    /// <summary>Every prop type (from the game's layouts) plus any other cSetInfoInsModel type on this map.</summary>
    public static IReadOnlyList<string> UnitClasses(StageDocument? stage) =>
        EnemyTemplateLibrary.Hints.Keys.Where(k => k.Info == InfoClass).Select(k => k.Unit)
            .Concat(stage?.Entities.Where(e => e.InfoClass == InfoClass && e.UnitClass != "uIm").Select(e => e.UnitClass) ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();

    public static string? NameOf(string unit, IReadOnlyDictionary<string, string>? userNames = null) =>
        userNames is not null && userNames.TryGetValue(unit, out var u) && !string.IsNullOrWhiteSpace(u) ? u : Looks.GetValueOrDefault(unit);

    public static IReadOnlyList<Entry> Build(StageDocument? stage, string? variant, IReadOnlyDictionary<string, string>? userNames = null)
    {
        var onMap = stage is null || variant is null ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            : stage.Entities.Where(e => e.Variant == variant && e.InfoClass == InfoClass && !e.IsAdded)
                   .GroupBy(e => e.UnitClass, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        return UnitClasses(stage).Select(c =>
            {
                string? n = NameOf(c, userNames);
                var hint = EnemyTemplateLibrary.Hints.FirstOrDefault(k => k.Key.Info == InfoClass && k.Key.Unit.Equals(c, StringComparison.OrdinalIgnoreCase));
                return new Entry(c, n ?? "(not named yet)", onMap.ContainsKey(c), onMap.GetValueOrDefault(c), n is not null, hint.Key.Unit is null ? null : hint.Value.Stage);
            })
            .OrderBy(e => e.Status).ThenByDescending(e => e.NameKnown).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
}

/// <summary>
/// Prop Catalogue → "Add to map": a copy of a plain cSetInfoInsModel record of the mode (one of the same type if there is one,
/// else any prop without a parent), placed at <c>position</c>; a type from another map gets its type data through
/// <see cref="StageDocument.SetUnitClass"/> (template from the stage where the game places it).
/// </summary>
public sealed class AddPropCommand : IEditCommand
{
    private readonly StageDocument _stage;
    private readonly DuplicateEntitiesCommand _dup;
    private readonly string? _retype;

    private AddPropCommand(StageDocument stage, DuplicateEntitiesCommand dup, string? retype, string unit)
    { _stage = stage; _dup = dup; _retype = retype; Description = $"Add {unit}"; }

    public string Description { get; }
    public PlacedEntity? Created => _dup.Created.FirstOrDefault();
    public bool FromOtherStage => _retype is not null;

    private static bool Plain(PlacedEntity e) =>
        string.IsNullOrEmpty(e.Info.GetString("mParentName")) && string.IsNullOrEmpty(e.Info.GetString("mName"));

    public static PlacedEntity? Source(StageDocument stage, string variant, string unit)
    {
        var props = stage.Entities.Where(e => e.Variant == variant && !e.IsAdded && e.InfoClass == PropCatalog.InfoClass && StageDocument.CanDuplicate(e))
                         .OrderByDescending(Plain).ThenBy(e => e.Id, StringComparer.Ordinal).ToList();
        return props.FirstOrDefault(e => e.UnitClass.Equals(unit, StringComparison.OrdinalIgnoreCase) && Plain(e))
               ?? props.FirstOrDefault(e => Plain(e) && e.UnitClass != "uIm" && stage.CanSetUnitClass(e, unit));
    }

    public static bool CanAdd(StageDocument stage, string variant, string unit) => !PropCatalog.CrashesGame(unit) && Source(stage, variant, unit) is not null;

    public static AddPropCommand Create(StageDocument stage, string variant, string unit, Vector3 position)
    {
        if (PropCatalog.CrashesGame(unit)) throw new InvalidOperationException($"{unit} is a vehicle from a story scene; it crashed the game in Mercenaries (test M17b).");
        var src = Source(stage, variant, unit) ?? throw new InvalidOperationException("This game mode has no prop record to copy.");
        var dup = new DuplicateEntitiesCommand(stage, [src], position - src.Position);
        return new AddPropCommand(stage, dup, src.UnitClass.Equals(unit, StringComparison.OrdinalIgnoreCase) ? null : unit, unit);
    }

    public void Do()
    {
        bool first = _dup.Created.Count == 0;
        _dup.Do();
        if (first && _retype is not null && Created is { } e) _stage.SetUnitClass(e, _retype);
    }

    public void Undo() => _dup.Undo();
}
