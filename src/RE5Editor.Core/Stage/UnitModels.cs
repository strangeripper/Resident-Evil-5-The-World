using RE5Editor.Core.Arc;

namespace RE5Editor.Core.Stage;

/// <summary>
/// A character model ready for display: bind-pose geometry, a texture lookup into its own archive and, for characters,
/// the first motion list (LMT) found in that archive for still poses.
/// </summary>
public sealed record UnitModel(string UnitClass, string ModelPath, MeshGeometry Geometry, Func<string, TexFile?> Textures)
{
    public string? MotionPath { get; init; }
    public LmtFile? Motions { get; init; }
    public byte[]? MotionData { get; init; }
    /// <summary>Raw MOD bytes, kept to rebuild the geometry for another skin.</summary>
    public byte[]? ModelData { get; init; }
    /// <summary>Skins (MTG next to the model), null when the model has none.</summary>
    public MontageTable? Montage { get; init; }
    /// <summary>True when no model is named after the unit and the catalogue picked the largest one in its archive.</summary>
    public bool ModelGuessed { get; init; }
    public int SkinCount => Montage?.Skins.Count ?? 0;
    private readonly Dictionary<int, MeshGeometry> _skins = [];

    /// <summary>Geometry showing skin <paramref name="skin"/> (null, out of range or no skins = the default display).</summary>
    public MeshGeometry ForSkin(int? skin)
    {
        if (skin is not { } k || Montage is null || ModelData is null || k < 0 || k >= Montage.Skins.Count) return Geometry;
        lock (_skins)
        {
            if (_skins.TryGetValue(k, out var g)) return g;
            g = Mod156.Read(ModelPath, ModelData, out _, grp => Montage.Shows(k, grp));
            _skins[k] = g;
            return g;
        }
    }

    /// <summary>Indices of the motions that exist (non-empty slots).</summary>
    public IReadOnlyList<int> MotionIndices => Motions?.Motions.Where(m => m is not null).Select(m => m!.Index).ToList() ?? [];

    /// <summary>
    /// Geometry in the first frame of motion <paramref name="motion"/> (null = bind pose). Falls back to the bind pose
    /// when the model has no skeleton or the motion does not exist.
    /// </summary>
    public MeshGeometry Posed(int? motion, int? skin = null)
    {
        var geo = ForSkin(skin);
        if (motion is not { } mi || geo.Skeleton is not { } sk || Motions is null || MotionData is null
            || mi < 0 || mi >= Motions.Motions.Count || Motions.Motions[mi] is not { } m) return geo;
        var (pos, nrm) = sk.Deform(geo, LmtFile.FirstFrameRotations(MotionData, m));
        return new MeshGeometry
        {
            Name = geo.Name, Positions = pos, Normals = nrm, Triangles = geo.Triangles,
            BoundsMin = geo.BoundsMin, BoundsMax = geo.BoundsMax, Uv0 = geo.Uv0, Uv1 = geo.Uv1,
            SubMeshes = geo.SubMeshes, Skeleton = sk, SkinBones = geo.SkinBones, SkinWeights = geo.SkinWeights,
        };
    }
}

/// <summary>
/// Finds the display model for a unit class (enemies uEmXX, items uItXXXX, weapons uWpXX, objects uOmXXXX). Verified locally: each enemy unit class uEmXX has an archive
/// nativePC_MT\Image\Archive\uEmXX.arc holding its model as an rModel under pawn\ (uEm10 → pawn\em\em10\model\em1000,
/// uEm21 → pawn\em\em10\model\em2100, uEm62 → pawn\em\em62\model\em6200), with lower-detail variants named *_low.
/// Archives are only read. Results (including failures) are cached per unit class.
/// </summary>
public sealed class UnitModelLibrary(string archiveDir)
{
    /// <summary>rMotionList (LMT) resource type hash, verified: em10_g00 etc. start with "LMT\0" version 51.</summary>
    public const uint LmtTypeHash = 0x76820D81;
    private readonly Dictionary<string, UnitModel?> _cache = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Log { get; } = [];

    public UnitModel? Get(string unitClass)
    {
        lock (_cache)
        {
            if (_cache.TryGetValue(unitClass, out var m)) return m;
            m = null;
            try { m = Load(unitClass, false); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            { Log.Add($"{unitClass}: model not loaded ({ex.Message})"); }
            _cache[unitClass] = m;
            return m;
        }
    }

    private readonly Dictionary<string, bool> _hasModel = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// False for types the game never draws: no archive of their own (uOmWallStick, uOmCrouch…), or an archive with motions
    /// only (uOmf201 and the other uOmf… types: motions the player plays there, no model).
    /// </summary>
    public bool HasAnyModel(string unitClass)
    {
        lock (_hasModel)
        {
            if (_hasModel.TryGetValue(unitClass, out var h)) return h;
            h = false;
            if (unitClass.Length > 0 && unitClass.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && File.Exists(Path.Combine(archiveDir, unitClass + ".arc")))
                try { h = ArcArchive.Open(Path.Combine(archiveDir, unitClass + ".arc")).Entries.Any(e => e.TypeHash == ResourceTypes.Model); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArcFormatException) { h = false; }
            return _hasModel[unitClass] = h;
        }
    }

    private readonly Dictionary<string, UnitModel?> _catalogCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// For the enemy catalogue: like <see cref="Get"/>, but when no model is named after the unit (story characters such as
    /// uEm86Irving_1 → em8600, uEm41 → em4000) the largest character model in its archive is shown instead
    /// (<see cref="UnitModel.ModelGuessed"/> = true). Display only.
    /// </summary>
    public UnitModel? GetForCatalog(string unitClass)
    {
        if (Get(unitClass) is { } exact) return exact;
        lock (_catalogCache)
        {
            if (_catalogCache.TryGetValue(unitClass, out var m)) return m;
            m = null;
            try { m = Load(unitClass, true); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            { Log.Add($"{unitClass}: model not loaded ({ex.Message})"); }
            _catalogCache[unitClass] = m;
            return m;
        }
    }

    private UnitModel? Load(string unitClass, bool fallback)
    {
        if (unitClass.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        string path = Path.Combine(archiveDir, unitClass + ".arc");
        if (!File.Exists(path)) { Log.Add($"{unitClass}: no {unitClass}.arc"); return null; }
        var arc = ArcArchive.Open(path);
        string code = unitClass.StartsWith("u", StringComparison.OrdinalIgnoreCase) ? unitClass[1..] : unitClass; // Em10
        string digits = code.Length > 2 ? code[2..] : code;                                                         // 10
        var models = arc.Entries.Where(e => e.TypeHash == ResourceTypes.Model && e.Path.StartsWith(@"pawn\", StringComparison.OrdinalIgnoreCase)
                                            && !e.Path.EndsWith("_low", StringComparison.OrdinalIgnoreCase)).ToList();
        // Only the model named after the unit (em2100 for uEm21, it0301 for uIt0301, wp0600 for uWp06). Archives
        // without one keep the marker: their other models (e.g. wp0c00 in uWp25) may belong to something else.
        var entry = models.FirstOrDefault(e => Path.GetFileName(e.Path).StartsWith(code[..2] + digits, StringComparison.OrdinalIgnoreCase));
        bool guessed = false;
        if (entry is null && fallback)
        {
            string prefix = code.Length >= 4 ? code[..4] : code; // Em86Irving_1 -> Em86
            entry = models.Where(e => Path.GetFileName(e.Path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).MaxBy(e => e.DecompressedSize)
                    ?? models.Where(e => e.Path.StartsWith(@"pawn\em\", StringComparison.OrdinalIgnoreCase) || e.Path.StartsWith(@"pawn\pl\", StringComparison.OrdinalIgnoreCase)).MaxBy(e => e.DecompressedSize)
                    ?? models.MaxBy(e => e.DecompressedSize); // items: uWp25 holds only wp0c00
            guessed = entry is not null;
        }
        if (entry is null) { if (!fallback) Log.Add($"{unitClass}: no model named after the unit in its archive"); return null; }
        byte[] modelData = arc.Extract(entry);
        var geo = Mod156.Read(entry.Path, modelData, out var warnings);
        MontageTable? montage = null;
        if (arc.Entries.FirstOrDefault(e => e.TypeHash == MontageTable.TypeHash && e.Path.Equals(entry.Path, StringComparison.OrdinalIgnoreCase)) is { } me)
        {
            try { montage = MontageTable.Parse(arc.Extract(me)); }
            catch (InvalidDataException ex) { Log.Add($"{unitClass}: skins not read ({ex.Message})"); }
        }
        foreach (var w in warnings.Take(5)) Log.Add(w);
        TexFile? Tex(string name) => arc.Find(name, ResourceTypes.Texture) is { } te ? TexFile.Parse(arc.Extract(te)) : null;
        // Motion list for still poses: the first LMT (type 0x76820D81) under pawn\ in path order (e.g. em10_g00).
        LmtFile? lmt = null; byte[]? lmtData = null; string? lmtPath = null;
        if (geo.Skeleton is not null &&
            arc.Entries.Where(e => e.TypeHash == LmtTypeHash && e.Path.StartsWith(@"pawn\", StringComparison.OrdinalIgnoreCase))
               .OrderBy(e => e.Path, StringComparer.OrdinalIgnoreCase).FirstOrDefault() is { } le)
        {
            try { lmtData = arc.Extract(le); lmt = LmtFile.Parse(lmtData); lmtPath = le.Path; }
            catch (InvalidDataException ex) { Log.Add($"{unitClass}: motions not read ({ex.Message})"); lmtData = null; }
        }
        return new UnitModel(unitClass, entry.Path, geo, Tex) { Motions = lmt, MotionData = lmtData, MotionPath = lmtPath, ModelData = modelData, Montage = montage, ModelGuessed = guessed };
    }
}
