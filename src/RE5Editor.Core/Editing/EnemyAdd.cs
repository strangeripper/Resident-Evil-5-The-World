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
    private sealed record Import(PlacedEntity Donor, SpawnReference Into, string Unit, string InfoClass, Xfs.XfsObject Info, Vector3 Position);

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

    /// <summary>Whether this type can be added to the mode: it is on the map, a record of a compatible class is, or it can come as a new kind.</summary>
    public static bool CanAdd(StageDocument stage, string variant, string unitClass) =>
        Sources(stage, variant, unitClass).Count > 0 || Donor(stage, variant, unitClass) is not null || CanImport(stage, variant, unitClass);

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
                       ?? throw new InvalidOperationException("This game mode has no start spawn table (StartEmSet).");
        if (src.Info.Field("mMontageNo") is not { Values: [byte[] { Length: 4 }] })
            throw new InvalidOperationException($"{unitClass} records have no skin field (mMontageNo).");
        var dup = new DuplicateEntitiesCommand(stage, [src], position - src.Position, startRef);
        return new AddEnemyCommand(stage, dup, skin, retype, $"Add {unitClass}{(skin == RandomSkin ? "" : $" (skin {skin + 1})")}");
    }

    public void Do()
    {
        if (_import is { } im)
        {
            if (_imported is null)
            {
                _imported = _stage.ImportInto(im.Donor, im.Into, im.Unit, im.InfoClass, im.Info);
                _imported.Position = im.Position;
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
