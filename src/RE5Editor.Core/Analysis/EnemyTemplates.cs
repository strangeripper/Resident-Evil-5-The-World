using RE5Editor.Core.Stage;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Core.Analysis;

/// <summary>
/// Type data for enemies that are not on the open map: the set-info record of an original placement of that type on another
/// stage, read from the game at run time. Used to add a type a map does not have (Enemy Catalogue) by copying a record of
/// the same set-info class that is on the map and taking every non-placement value (health, arms, attributes, skin …)
/// from the original. Evidence: in-game tests M3 (type data must come from the new type) and M14.
/// </summary>
public sealed class EnemyTemplateLibrary(string archiveDir)
{
    /// <summary>
    /// Where an original record of each (unit class, set-info class) is found: a Mercenaries map (merce) when there is one,
    /// otherwise the first stage it appears on. Generated with <c>TEMPLATES=1 RE5Editor.Cli unit-classes &lt;Archive dir&gt;</c>
    /// on the Steam release (2026-12-10). Only the location is stored; the values are read from the game.
    /// </summary>
    public static readonly IReadOnlyDictionary<(string Unit, string Info), (string Stage, string Variant)> Hints =
        new Dictionary<(string, string), (string, string)>
    {
        // Props (cSetInfoInsModel), KIND=Object; uIm left out (names a model of its own stage in mName).
        [("uEm99Civilian_corpse", "cSetInfoInsModel")] = ("s307", "(root)"),
        [("uOm0010", "cSetInfoInsModel")] = ("s115", "(root)"),
        [("uOm0011", "cSetInfoInsModel")] = ("s115", "(root)"),
        [("uOm0012", "cSetInfoInsModel")] = ("s115", "(root)"),
        [("uOm0013", "cSetInfoInsModel")] = ("s115", "(root)"),
        [("uOm0016", "cSetInfoInsModel")] = ("s106", "(root)"),
        [("uOm001c", "cSetInfoInsModel")] = ("s503", "(root)"),
        [("uOm002c", "cSetInfoInsModel")] = ("s100", "(root)"),
        [("uOm002d", "cSetInfoInsModel")] = ("s100", "(root)"),
        [("uOm002e", "cSetInfoInsModel")] = ("s100", "(root)"),
        [("uOm0031", "cSetInfoInsModel")] = ("s100", "(root)"),
        [("uOm0034", "cSetInfoInsModel")] = ("s307", "(root)"),
        [("uOm0034Dsp", "cSetInfoInsModel")] = ("s307", "(root)"),
        [("uOm0100", "cSetInfoInsModel")] = ("s400", "merce"),
        [("uOm0206", "cSetInfoInsModel")] = ("s700", "(root)"),
        [("uOm0823", "cSetInfoInsModel")] = ("s117", "(root)"),
        [("uOm0859", "cSetInfoInsModel")] = ("s705", "(root)"),
        [("uOm087a", "cSetInfoInsModel")] = ("s313", "(root)"),
        [("uOm087b", "cSetInfoInsModel")] = ("s403", "merce"),
        [("uOm0886", "cSetInfoInsModel")] = ("s400", "merce"),
        [("uOm0888", "cSetInfoInsModel")] = ("s100", "(root)"),
        [("uOm0889", "cSetInfoInsModel")] = ("s400", "merce"),
        [("uOm088a", "cSetInfoInsModel")] = ("s400", "merce"),
        [("uOm088b", "cSetInfoInsModel")] = ("s402", "merce"),
        [("uOm088c", "cSetInfoInsModel")] = ("s300", "(root)"),
        [("uOm088d", "cSetInfoInsModel")] = ("s404", "merce"),
        [("uOm0890", "cSetInfoInsModel")] = ("s400", "merce"),
        [("uOm089b", "cSetInfoInsModel")] = ("s500", "(root)"),
        [("uOm089fDisp", "cSetInfoInsModel")] = ("s116", "(root)"),
        [("uOm08ba", "cSetInfoInsModel")] = ("s103", "(root)"),
        [("uOm08bd", "cSetInfoInsModel")] = ("s404", "merce"),
        [("uOm08c0", "cSetInfoInsModel")] = ("s106", "(root)"),
        [("uOm08c8", "cSetInfoInsModel")] = ("s405", "merce"),
        [("uOm08d8", "cSetInfoInsModel")] = ("s308", "(root)"),
        [("uOm08db", "cSetInfoInsModel")] = ("s202", "(root)"),
        [("uOm08f0", "cSetInfoInsModel")] = ("s114", "(root)"),
        [("uOm08f1", "cSetInfoInsModel")] = ("s118", "(root)"),
        [("uOm08f2", "cSetInfoInsModel")] = ("s113", "(root)"),
        [("uOm08fa", "cSetInfoInsModel")] = ("s102", "(root)"),
        [("uOm090b_SteelBox", "cSetInfoInsModel")] = ("s307", "(root)"),
        [("uOm0912", "cSetInfoInsModel")] = ("s119", "(root)"),
        [("uOm0912_s119Tram", "cSetInfoInsModel")] = ("s107", "(root)"),
        [("uOm091d", "cSetInfoInsModel")] = ("s109", "(root)"),
        [("uOm092d", "cSetInfoInsModel")] = ("s303", "(root)"),
        [("uOm092e_LaserBlock", "cSetInfoInsModel")] = ("s303", "(root)"),
        [("uOm0934", "cSetInfoInsModel")] = ("s104", "(root)"),
        [("uOm0937", "cSetInfoInsModel")] = ("s302", "(root)"),
        [("uOm1302Track", "cSetInfoInsModel")] = ("s108", "(root)"),
        [("uOm1303_Truck", "cSetInfoInsModel")] = ("s104", "(root)"),
        [("uOm1304", "cSetInfoInsModel")] = ("s109", "(root)"),
        [("uOm1306", "cSetInfoInsModel")] = ("s200", "(root)"),
        [("uOm1307Pl", "cSetInfoInsModel")] = ("s205", "(root)"),
        [("uOm1308", "cSetInfoInsModel")] = ("s204", "(root)"),
        [("uOm130f", "cSetInfoInsModel")] = ("s506", "(root)"),
        [("uOm1312", "cSetInfoInsModel")] = ("s600", "(root)"),
        [("uOm1316", "cSetInfoInsModel")] = ("s105", "(root)"),
        [("uOma004_Collapse", "cSetInfoInsModel")] = ("s301", "(root)"),
        [("uOma005_Stairs", "cSetInfoInsModel")] = ("s301", "(root)"),
        [("uOma006", "cSetInfoInsModel")] = ("s301", "(root)"),
        [("uOma00c_UroAction", "cSetInfoInsModel")] = ("s503", "(root)"),
        [("uOma00e_UroWall", "cSetInfoInsModel")] = ("s504", "(root)"),
        [("uOma00f_UroPunch", "cSetInfoInsModel")] = ("s504", "(root)"),
        [("uOma011_CrouchPoint", "cSetInfoInsModel")] = ("s204", "(root)"),
        [("uOma012_CrouchPoint", "cSetInfoInsModel")] = ("s204", "(root)"),
        [("uOma013_Uro2B", "cSetInfoInsModel")] = ("s504", "(root)"),
        [("uOma016", "cSetInfoInsModel")] = ("s301", "(root)"),
        [("uOmdc99", "cSetInfoInsModel")] = ("s701", "(root)"),
        [("uOmdc99Dsp", "cSetInfoInsModel")] = ("s701", "(root)"),
        [("uOmdc99DspB", "cSetInfoInsModel")] = ("s701", "(root)"),
        [("uOmdc99DspC", "cSetInfoInsModel")] = ("s701", "(root)"),
        [("uOmdc99DspD", "cSetInfoInsModel")] = ("s701", "(root)"),
        [("uOmdc99DspE", "cSetInfoInsModel")] = ("s701", "(root)"),
        [("uOmdd00_Pl1", "cSetInfoInsModel")] = ("s100", "(root)"),
        [("uOmdd01_Pl2", "cSetInfoInsModel")] = ("s100", "(root)"),
        [("uOmdd02_Pl3", "cSetInfoInsModel")] = ("s203", "(root)"),
        [("uOmde8a", "cSetInfoInsModel")] = ("s117", "(root)"),
        [("uOmde99", "cSetInfoInsModel")] = ("s114", "(root)"),
        [("uOmde9a", "cSetInfoInsModel")] = ("s103", "(root)"),
        [("uOmf900", "cSetInfoInsModel")] = ("s706", "(root)"),
        [("uOmf901", "cSetInfoInsModel")] = ("s703", "(root)"),
        [("uS307_BeltShutter", "cSetInfoInsModel")] = ("s307", "(root)"),
        [("uEm0b", "cSetInfoEm0b")] = ("s402", "merce"),
        [("uEm0b", "cSetInfoEnemy")] = ("s301", "(root)"),
        [("uEm0c", "cSetInfoEm0c")] = ("s105", "(root)"),
        [("uEm10", "cSetInfoEm10")] = ("s400", "merce"),
        [("uEm11", "cSetInfoEm10")] = ("s400", "merce"),
        [("uEm12", "cSetInfoEm10")] = ("s402", "merce"),
        [("uEm13", "cSetInfoEm10")] = ("s401", "merce"),
        [("uEm14", "cSetInfoEm10")] = ("s404", "merce"),
        [("uEm1d", "cSetInfoEm10")] = ("s100", "(root)"),
        [("uEm1e", "cSetInfoEm10")] = ("s100", "(root)"),
        [("uEm20", "cSetInfoEnemy")] = ("s400", "merce"),
        [("uEm21", "cSetInfoEm10")] = ("s400", "merce"),
        [("uEm22", "cSetInfoEm22")] = ("s406", "merce"),
        [("uEm23", "cSetInfoEm10")] = ("s405", "merce"),
        [("uEm24", "cSetInfoEm10")] = ("s402", "merce"),
        [("uEm26", "cSetInfoEnemy")] = ("s407", "merce"),
        [("uEm27", "cSetInfoEm27")] = ("s700", "set00"),
        [("uEm27", "cSetInfoEnemy")] = ("s701", "set00"),
        [("uEm30", "cSetInfoEm30")] = ("s104", "(root)"),
        [("uEm31", "cSetInfoEm31")] = ("s119", "(root)"),
        [("uEm32", "cSetInfoEm32")] = ("s404", "merce"),
        [("uEm34", "cSetInfoEm34")] = ("s401", "merce"),
        [("uEm3401", "cSetInfoEm3401")] = ("s307", "(root)"),
        [("uEm40", "cSetInfoEm40")] = ("s103", "(root)"),
        [("uEm40Dummy", "cSetInfoEnemy")] = ("s103", "(root)"),
        [("uEm41", "cSetInfoEnemy")] = ("s308", "(root)"),
        [("uEm42", "cSetInfoEnemy")] = ("s511", "(root)"),
        [("uEm43", "cSetInfoEnemy")] = ("s304", "(root)"),
        [("uEm44", "cSetInfoEm44")] = ("s108", "(root)"),
        [("uEm45", "cSetInfoEm45")] = ("s111", "(root)"),
        [("uEm46", "cSetInfoEm10")] = ("s205", "(root)"),
        [("uEm52", "cSetInfoEm52")] = ("s109", "(root)"),
        [("uEm60", "cSetInfoEnemy")] = ("s305", "(root)"),
        [("uEm61", "cSetInfoEm61")] = ("s100", "(root)"),
        [("uEm62", "cSetInfoEm62")] = ("s400", "merce"),
        [("uEm63", "cSetInfoEm63")] = ("s200", "(root)"),
        [("uEm63", "cSetInfoEnemy")] = ("s200", "(root)"),
        [("uEm65", "cSetInfoEm65")] = ("s107", "(root)"),
        [("uEm66", "cSetInfoEnemy")] = ("s200", "(root)"),
        [("uEm6c", "cSetInfoEm6c")] = ("s104", "(root)"),
        [("uEm6c", "cSetInfoEnemy")] = ("s116", "(root)"),
        [("uEm6d", "cSetInfoEm6d")] = ("s107", "(root)"),
        [("uEm6f", "cSetInfoEm6f")] = ("s119", "(root)"),
        [("uEm70", "cSetInfoEm70")] = ("s300", "(root)"),
        [("uEm71", "cSetInfoEm71")] = ("s305", "(root)"),
        [("uEm80", "cSetInfoEm80")] = ("s309", "(root)"),
        [("uEm81", "cSetInfoEm81")] = ("s506", "(root)"),
        [("uEm82", "cSetInfoEm82")] = ("s508", "(root)"),
        [("uEm83", "cSetInfoEm83")] = ("s309", "(root)"),
        [("uEm84", "cSetInfoEm84")] = ("s309", "(root)"),
        [("uEm89Spencer", "cSetInfoEnemy")] = ("s706", "set00"),
        [("uEm8c", "cSetInfoEnemy")] = ("s508", "(root)"),
        [("uEm8e", "cSetInfoEnemy")] = ("s508", "(root)"),
        [("uEm92", "cSetInfoEm10")] = ("s102", "(root)"),
        [("uEm97Butcher", "cSetInfoEnemy")] = ("s100", "(root)"),
        [("uEma2", "cSetInfoEm81")] = ("s706", "set00"),
    };

    /// <summary>Set-info classes a unit class is placed with, the type's own class first, the generic cSetInfoEnemy last.</summary>
    public static IReadOnlyList<string> InfoClassesOf(string unit) =>
        Hints.Keys.Where(k => k.Unit.Equals(unit, StringComparison.OrdinalIgnoreCase)).Select(k => k.Info)
             .OrderBy(i => i == "cSetInfoEnemy").ToList();

    private readonly Dictionary<string, StageDocument?> _docs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string, string), XfsObject?> _cache = [];

    public List<string> Log { get; } = [];

    /// <summary>
    /// Template for the story-map enemy script (StageDocument.StorySlot): Train Station's "em01" FSM (s119 fsm\emset01),
    /// one state that sets its list of enemies and finishes; read from the player's own game files.
    /// </summary>
    public byte[]? StoryScript()
    {
        string path = Path.Combine(archiveDir, "s119.arc");
        if (!File.Exists(path)) return null;
        var arc = Arc.ArcArchive.Open(path);
        var e = arc.Entries.FirstOrDefault(x => x.Path.Equals(@"stage\s119\soft\fsm\emset01", StringComparison.OrdinalIgnoreCase) && x.TypeHash == Arc.ResourceTypes.AiFsm);
        return e is null ? null : arc.Extract(e);
    }

    /// <summary>
    /// Template for the area-mode story script (StageDocument area mode): The Mines' fix\killbat_2 (s107), two states:
    /// AreaHit on a numbered box, then EnemySet + Finish; read from the player's own game files.
    /// </summary>
    public byte[]? StoryAreaScript()
    {
        string path = Path.Combine(archiveDir, "s107.arc");
        if (!File.Exists(path)) return null;
        var arc = Arc.ArcArchive.Open(path);
        var e = arc.Entries.FirstOrDefault(x => x.Path.Equals(@"stage\s107\soft\fsm\fix\killbat_2", StringComparison.OrdinalIgnoreCase) && x.TypeHash == Arc.ResourceTypes.AiFsm);
        return e is null ? null : arc.Extract(e);
    }

    /// <summary>
    /// Template enemy layout file for story maps without one (StageDocument.EnsureStoryDonor): Public Assembly's s114_em00
    /// (town Majini, cSetInfoEm10); only its first record is kept, which is an original record (edits only append).
    /// </summary>
    public byte[]? StoryLayout()
    {
        string path = Path.Combine(archiveDir, "s114.arc");
        if (!File.Exists(path)) return null;
        var arc = Arc.ArcArchive.Open(path);
        var e = arc.Entries.FirstOrDefault(x => x.Path.Equals(@"stage\s114\soft\s114_em00", StringComparison.OrdinalIgnoreCase) && x.TypeHash == Arc.ResourceTypes.Layout);
        return e is null ? null : arc.Extract(e);
    }

    /// <summary>The set-info of a typical original <paramref name="unit"/> record of class <paramref name="info"/>, or null.</summary>
    public XfsObject? Find(string unit, string info)
    {
        lock (_cache)
        {
            if (_cache.TryGetValue((unit, info), out var hit)) return hit;
            XfsObject? found = null;
            if (Hints.FirstOrDefault(k => k.Key.Unit.Equals(unit, StringComparison.OrdinalIgnoreCase) && k.Key.Info == info) is { Key.Unit: not null } h
                && Doc(h.Value.Stage) is { } doc)
            {
                // Typical record: not scripted (mIsActing), not walking to a set point (mIsGoto), on the hinted variant first.
                var cands = doc.Entities.Where(e => !e.IsAdded && e.Kind is EntityKind.Enemy or EntityKind.Object && e.InfoClass == info
                                                    && e.UnitClass.Equals(unit, StringComparison.OrdinalIgnoreCase)).ToList();
                bool Plain(PlacedEntity e) => e.Info.GetInteger("mIsActing") is null or 0 && e.Info.GetInteger("mIsGoto") is null or 0
                                               && string.IsNullOrEmpty(e.Info.GetString("mParentName"));
                var pick = cands.Where(e => e.Variant == h.Value.Variant).OrderByDescending(Plain).ThenByDescending(e => e.SpawnsAtStart).FirstOrDefault()
                           ?? cands.OrderByDescending(Plain).FirstOrDefault();
                found = pick?.Info;
                Log.Add(pick is null ? $"{unit}: no {info} record on {h.Value.Stage}" : $"{unit}: type data from {pick.Id}");
            }
            _cache[(unit, info)] = found;
            return found;
        }
    }

    private StageDocument? Doc(string stage)
    {
        if (_docs.TryGetValue(stage, out var d)) return d;
        d = null;
        string path = Path.Combine(archiveDir, stage + ".arc");
        try { if (File.Exists(path)) d = StageDocument.Open(path, stage, ""); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { Log.Add($"{stage}: {ex.Message}"); }
        _docs[stage] = d;
        return d;
    }
}
