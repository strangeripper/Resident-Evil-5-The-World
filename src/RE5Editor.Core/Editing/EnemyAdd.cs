using System.Numerics;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Editing;

/// <summary>
/// Enemy catalogue → "Add to map": a copy of an original record of the chosen type in the current game mode, placed at
/// <c>position</c>, listed in the start spawn table (StartEmSet) so it is there when the match begins, with its skin set
/// through mMontageNo (RandomSkin = keep the type's usual value). Uses the same machinery as Remix "bosses at the start" (M10, M12b).
/// </summary>
public sealed class AddEnemyCommand : IEditCommand
{
    public const uint RandomSkin = 0xFFFFFFFF;
    private readonly DuplicateEntitiesCommand? _dup;
    private readonly uint _skin;
    private readonly StageDocument _stage;
    private readonly string? _retype;
    private readonly Import? _import;
    private PlacedEntity? _imported;
    private List<(SpawnReference, int)>? _removed;

    /// <summary>A record of a new kind for this map: donor record + spawn table here, set-info from another stage.</summary>
    /// <param name="Into">Spawn table to list the copy in; null on story maps (the copy keeps the donor's event tables).</param>
    private sealed record Import(PlacedEntity Donor, SpawnReference? Into, string Unit, string InfoClass, Xfs.XfsObject Info, Vector3 Position);

    private AddEnemyCommand(StageDocument stage, DuplicateEntitiesCommand? dup, uint skin, string? retype, string description, Import? import = null)
    { _stage = stage; _dup = dup; _skin = skin; _retype = retype; Description = description; _import = import; }

    /// <summary>True when the type is not on the map and its data comes from another stage (confirmed in game, M14).</summary>
    public bool FromOtherStage => _retype is not null || _import is not null;

    /// <summary>True when the map had no record of this kind and one was added to its layout file (new class in the file).</summary>
    public bool NewKind => _import is not null;

    public string Description { get; }
    public PlacedEntity? Created => _import is not null ? _imported : _dup!.Created.FirstOrDefault();

    /// <summary>Original records of this type in the mode that can be copied (none = the type is not on this map in this mode).</summary>
    public static IReadOnlyList<PlacedEntity> Sources(StageDocument stage, string variant, string unitClass) =>
        stage.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy && !e.IsAdded && StageDocument.CanDuplicate(e)
                                  && e.UnitClass.Equals(unitClass, StringComparison.OrdinalIgnoreCase))
             .OrderByDescending(e => e.SpawnsAtStart).ThenBy(e => e.Id, StringComparer.Ordinal).ToList();

    /// <summary>
    /// For a type that is not on the map: a record on the map with a set-info class this type is placed with elsewhere in
    /// the game (e.g. any cSetInfoEm10 majini for uEm14), to copy and retype. Needs <see cref="StageDocument.ExternalTemplate"/>.
    /// </summary>
    public static PlacedEntity? Donor(StageDocument stage, string variant, string unitClass)
    {
        if (stage.ExternalTemplate is null) return null;
        foreach (var info in Analysis.EnemyTemplateLibrary.InfoClassesOf(unitClass))
        {
            var d = stage.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy && !e.IsAdded && e.InfoClass == info && StageDocument.CanDuplicate(e))
                         .OrderByDescending(e => e.SpawnsAtStart).ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault();
            if (d is not null) return d;
        }
        return null;
    }

    /// <summary>Whether the mode has a start spawn table (StartEmSet) that added enemies go into.</summary>
    public static bool HasStartTable(StageDocument stage, string variant) =>
        stage.Entities.Where(e => e.Variant == variant).SelectMany(e => e.SpawnRefs).Any(r => r.IsStart);

    /// <summary>Whether this type can be added to the mode: it is on the map, a record of a compatible class is, or it can come as a new kind.</summary>
    public static bool CanAdd(StageDocument stage, string variant, string unitClass) =>
        HasStartTable(stage, variant)
            ? Sources(stage, variant, unitClass).Count > 0 || Donor(stage, variant, unitClass) is not null || CanImport(stage, variant, unitClass)
            : stage.HasTriggerTable && (StoryCandidates(stage, variant, unitClass).Any() || CanImportOnStoryMap(stage, variant, unitClass)
                                        || (stage.CanMakeStoryDonor && ImportableType(stage, unitClass)));

    private static bool ImportableType(StageDocument stage, string unitClass) =>
        stage.ExternalTemplate is not null && !Analysis.EnemyCatalog.NewKindBlocked.Contains(unitClass)
        && Analysis.EnemyTemplateLibrary.InfoClassesOf(unitClass).Any(i => i != "cSetInfoInsModel");

    /// <summary>Story-map enemy records that can be copied, plus the editor's hidden record (StageDocument.StoryDonor).</summary>
    private static IEnumerable<PlacedEntity> StoryPool(StageDocument stage, string variant) =>
        // The hidden record sits in a file the map never had, which the game ignores (M33–M36): only for diagnostics.
        stage.StoryDonor is { } d && variant == "(root)" && stage.StoryDonorFileNumber is not null ? stage.Entities.Append(d)
        : stage.StoryDonor is { } d2 ? stage.Entities.Where(e => e.Resource != d2.Resource) : stage.Entities;

    /// <summary>Story map: a type with no fitting record here can still come as a new kind, copying any enemy in an event table.</summary>
    public static bool CanImportOnStoryMap(StageDocument stage, string variant, string unitClass) =>
        ImportableType(stage, unitClass) && StoryDonors(stage, variant).Any();

    /// <summary>Whether the story map has any enemy record new enemies can be copied from.</summary>
    public static bool StoryPoolAny(StageDocument stage) => StoryDonors(stage, "(root)").Any();

    private static IEnumerable<PlacedEntity> StoryDonors(StageDocument stage, string variant) =>
        StoryPool(stage, variant).Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy && !e.IsAdded && StageDocument.CanDuplicate(e)
                                  && !stage.NextIndexClaimed(e));

    /// <summary>
    /// Story maps (no start list): enemies already here that a new enemy of this type can copy. Each is listed in the map's
    /// own event tables (2026-12-13, spawn-refs: s102 s102_ev00/set_em00_, s200 EmMng/EmSet_fort, s305 set_em01/PL_FIND…),
    /// so a copy listed in the same tables comes in with it. Same type, or a record kind this type is placed with elsewhere
    /// in the game (retyped like <see cref="Donor"/>). New record kinds are not offered on story maps.
    /// </summary>
    public static IEnumerable<PlacedEntity> StoryCandidates(StageDocument stage, string variant, string unitClass)
    {
        var infos = stage.ExternalTemplate is null ? [] : Analysis.EnemyTemplateLibrary.InfoClassesOf(unitClass).ToHashSet();
        return StoryPool(stage, variant).Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy && !e.IsAdded
                                         && StageDocument.CanDuplicate(e) && !stage.NextIndexClaimed(e)
                                         && (e.UnitClass.Equals(unitClass, StringComparison.OrdinalIgnoreCase) || infos.Contains(e.InfoClass)));
    }

    /// <summary>On a story map: the enemy the new one copies and comes in with (null on maps with a start list).</summary>
    public PlacedEntity? JoinsWith { get; private init; }

    /// <summary>
    /// Types whose record kind is not on this map: their kind can be added to a layout file (research 2026-12-11) when the
    /// game has an original record of the type and the mode has an enemy record to copy the outer record and spawn entry from.
    /// </summary>
    public static bool CanImport(StageDocument stage, string variant, string unitClass) =>
        stage.ExternalTemplate is not null && !Analysis.EnemyCatalog.NewKindBlocked.Contains(unitClass)
        && Analysis.EnemyTemplateLibrary.InfoClassesOf(unitClass).Any(i => i != "cSetInfoInsModel") && ImportDonor(stage, variant) is not null;

    private static PlacedEntity? ImportDonor(StageDocument stage, string variant) =>
        stage.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy && !e.IsAdded && e.SpawnRefs.Count > 0 && StageDocument.CanDuplicate(e))
             .OrderByDescending(e => e.SpawnsAtStart).ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault();

    /// <param name="skin">Skin index, or <see cref="RandomSkin"/>.</param>
    public static AddEnemyCommand Create(StageDocument stage, string variant, string unitClass, uint skin, Vector3 position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
            throw new ArgumentException("Position is not a number.");
        if (!HasStartTable(stage, variant)) return CreateOnStoryMap(stage, variant, unitClass, skin, position);
        string? retype = null;
        var src = Sources(stage, variant, unitClass).FirstOrDefault();
        if (src is null && Donor(stage, variant, unitClass) is { } donor)
        {
            if (stage.ExternalTemplate!(unitClass, donor.InfoClass) is null)
                throw new InvalidOperationException($"No original {unitClass} record found in the game to copy its type data from.");
            src = donor; retype = unitClass;
        }
        var startRef0 = stage.Entities.Where(e => e.Variant == variant).SelectMany(e => e.SpawnRefs).FirstOrDefault(r => r.IsStart);
        if (src is null && startRef0 is not null && CanImport(stage, variant, unitClass))
        {
            foreach (var info in Analysis.EnemyTemplateLibrary.InfoClassesOf(unitClass).Where(i => i != "cSetInfoInsModel"))
                if (stage.ExternalTemplate!(unitClass, info) is { } foreign)
                    return new AddEnemyCommand(stage, null, skin, null, $"Add {unitClass}{(skin == RandomSkin ? "" : $" (skin {skin + 1})")}",
                        new Import(ImportDonor(stage, variant)!, startRef0, unitClass, info, foreign, position));
            throw new InvalidOperationException($"No original {unitClass} record found in the game to copy.");
        }
        if (src is null)
            throw new InvalidOperationException($"{unitClass} cannot be added to this map in this game mode: no enemy here uses the same kind of record ({string.Join(" or ", Analysis.EnemyTemplateLibrary.InfoClassesOf(unitClass).DefaultIfEmpty("unknown"))}).");
        var startRef = stage.Entities.Where(e => e.Variant == variant).SelectMany(e => e.SpawnRefs).FirstOrDefault(r => r.IsStart)
                       ?? throw new InvalidOperationException("This game mode has no start list to add enemies to.");
        if (src.Info.Field("mMontageNo") is not { Values: [byte[] { Length: 4 }] })
            throw new InvalidOperationException($"{unitClass} records have no skin field (mMontageNo).");
        var dup = new DuplicateEntitiesCommand(stage, [src], position - src.Position, startRef);
        return new AddEnemyCommand(stage, dup, skin, retype, $"Add {unitClass}{(skin == RandomSkin ? "" : $" (skin {skin + 1})")}");
    }

    /// <summary>
    /// Story map: copy the nearest suitable enemy record (<see cref="StoryCandidates"/>), list the copy only in the editor's
    /// own script (<see cref="StageDocument.StorySlot"/>: set as soon as the player is in the map), move it to
    /// <paramref name="position"/> and give it the chosen type and skin. (Joining the map's own event lists was tried first;
    /// in game the copies were not seen unless the list was set all at once, 2026-12-13.)
    /// </summary>
    private static AddEnemyCommand CreateOnStoryMap(StageDocument stage, string variant, string unitClass, uint skin, Vector3 position)
    {
        if (stage.CanMakeStoryDonor) stage.EnsureStoryDonor(); // map without enemy files: the editor's own file and record
        var src = StoryCandidates(stage, variant, unitClass)
                      .Where(e => e.UnitClass.Equals(unitClass, StringComparison.OrdinalIgnoreCase) || stage.ExternalTemplate!(unitClass, e.InfoClass) is not null)
                      .OrderBy(e => Vector3.DistanceSquared(e.Position, position)).ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault();
        if (src is null)
        {
            // No record of a fitting kind here: bring the type in as a new kind of record, copying the nearest enemy's
            // record and event-table entries (as ImportInto does on Mercenaries maps with the start list).
            if (!CanImportOnStoryMap(stage, variant, unitClass))
                throw new InvalidOperationException($"{unitClass} can't be added to this map: " +
                    (Analysis.EnemyCatalog.NewKindBlocked.Contains(unitClass) ? "this type doesn't work when brought to another map." : "no enemy here is brought in by the map's events."));
            var donor = StoryDonors(stage, variant).OrderBy(e => Vector3.DistanceSquared(e.Position, position)).ThenBy(e => e.Id, StringComparer.Ordinal).First();
            foreach (var info in Analysis.EnemyTemplateLibrary.InfoClassesOf(unitClass).Where(i => i != "cSetInfoInsModel"))
                if (stage.ExternalTemplate!(unitClass, info) is { } foreign)
                    return new AddEnemyCommand(stage, null, skin, null, $"Add {unitClass}{(skin == RandomSkin ? "" : $" (skin {skin + 1})")}",
                        new Import(donor, stage.StorySlot(position), unitClass, info, foreign, position)) { JoinsWith = donor };
            throw new InvalidOperationException($"No original {unitClass} record found in the game to copy.");
        }
        if (src.Info.Field("mMontageNo") is not { Values: [byte[] { Length: 4 }] } && skin != RandomSkin)
            throw new InvalidOperationException($"{unitClass} records here have no skin setting; pick the usual look.");
        string? retype = src.UnitClass.Equals(unitClass, StringComparison.OrdinalIgnoreCase) ? null : unitClass;
        var dup = new DuplicateEntitiesCommand(stage, [src], position - src.Position, stage.StorySlot(position));
        return new AddEnemyCommand(stage, dup, skin, retype, $"Add {unitClass}{(skin == RandomSkin ? "" : $" (skin {skin + 1})")}") { JoinsWith = src };
    }

    /// <summary>
    /// A copy of a story-map record must not replay the original's script: it is not in that record's cutscene
    /// (mIsActing) and should not walk off to the original's set point (mIsGoto).
    /// </summary>
    private static void Unscript(PlacedEntity e)
    {
        foreach (var f in new[] { "mIsActing", "mIsGoto" })
            if (e.Info.Field(f) is { Values: [byte[] { Length: 1 }] } fld) fld.Values[0] = new byte[] { 0 };
    }

    public void Do()
    {
        if (_import is { } im)
        {
            if (_imported is null)
            {
                _imported = im.Into is { } into ? _stage.ImportInto(im.Donor, into, im.Unit, im.InfoClass, im.Info)
                                                 : _stage.ImportWithTables(im.Donor, im.Unit, im.InfoClass, im.Info);
                _imported.Position = im.Position;
                if (im.Into is { } slot && _stage.IsStoryScript(slot.Fsm)) Unscript(_imported);
                if (_skin != RandomSkin && _imported.Info.Field("mMontageNo") is { Values: [byte[] { Length: 4 }] } mf)
                    mf.Values[0] = BitConverter.GetBytes(_skin);
            }
            else _stage.RestoreAdded(_imported, _removed!);
            return;
        }
        bool first = _dup!.Created.Count == 0;
        _dup.Do();
        if (!first || Created is not { } e) return;
        if (_retype is not null) _stage.SetUnitClass(e, _retype);
        if (JoinsWith is not null) Unscript(e);
        // RandomSkin = keep the value the type's own records use (0xFFFFFFFF on uEm10 = random, but uEm21 uses 0 and M3 showed a
        // wrong value can leave a part missing), so only an explicit skin is written.
        if (_skin != RandomSkin && e.Info.Field("mMontageNo") is { Values: [byte[] { Length: 4 }] } f)
            f.Values[0] = BitConverter.GetBytes(_skin);
    }

    public void Undo()
    {
        if (_import is not null) _removed = _stage.RemoveAdded(_imported!);
        else _dup!.Undo();
    }
}
