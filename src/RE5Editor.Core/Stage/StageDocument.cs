using System.Numerics;
using System.Text.RegularExpressions;
using RE5Editor.Core.Arc;
using RE5Editor.Core.Integrity;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Core.Stage;

public enum EntityKind { Enemy, Item, Object, Other }

/// <summary>
/// A placed entity backed by one rLayout set-info record (class with mPosition/mAngle).
/// Identity is stable across sessions: archive entry path + record index within mSetInfos.
/// Records added by the editor are appended, so existing indices never shift.
/// </summary>
public sealed class PlacedEntity
{
    public required string Id { get; init; }
    public required EntityKind Kind { get; init; }
    public required string Variant { get; init; }
    public required string SourceEntry { get; init; }
    public required string GroupName { get; init; }
    public required int RecordIndex { get; init; }
    public required string InfoClass { get; init; }
    /// <summary>The mSetInfos element (mID, mInfoClass, mUnitClass, mpInfo).</summary>
    public required XfsObject Record { get; init; }
    public required XfsObject Info { get; init; }
    public required LayoutResource Resource { get; init; }
    public required string OriginalUnitClass { get; init; }
    public Vector3 OriginalPosition { get; init; }
    public Vector3 OriginalAngle { get; init; }
    /// <summary>Id of the entity this one was duplicated from; null for records present in the game data.</summary>
    public string? DuplicatedFrom { get; init; }

    /// <summary>
    /// Child objects that carry a copy of the transform. Every cSetInfoItem in s400–s407 (2,668 records) has exactly one
    /// mItemSet whose Pos/Ang equal mPosition/mAngle (verified locally), so they are kept in step.
    /// </summary>
    internal List<XfsObject> TransformMirrors { get; } = [];

    public string UnitClass => Record.GetString("mUnitClass") ?? "?";

    public Vector3 Position
    {
        get => Info.GetVector3("mPosition") ?? Vector3.Zero;
        set { Info.SetVector3("mPosition", value); foreach (var m in TransformMirrors) m.SetVector3("Pos", value); }
    }

    /// <summary>Euler angles in radians (x, y = yaw, z), as stored in mAngle.</summary>
    public Vector3 Angle
    {
        get => Info.GetVector3("mAngle") ?? Vector3.Zero;
        set { Info.SetVector3("mAngle", value); foreach (var m in TransformMirrors) m.SetVector3("Ang", value); }
    }

    /// <summary>Item id stored in mItemSet (items only).</summary>
    public long? ItemId => TransformMirrors.FirstOrDefault()?.GetInteger("ItemId");

    public bool IsAdded => DuplicatedFrom is not null;
    /// <summary>Id of the record whose spawn records this added record took over (<see cref="StageDocument.TransferSpawns"/>).</summary>
    public string? TookSpawnsFrom { get; set; }
    /// <summary>True when the editor removed this record from every spawn table that referenced it.</summary>
    public bool IsSpawnDisabled => DisabledReferences.Count > 0;
    internal List<SpawnReference> DisabledReferences { get; } = [];

    public bool IsModified => IsAdded || IsSpawnDisabled || UnitClass != OriginalUnitClass
                              || Position != OriginalPosition || Angle != OriginalAngle || FieldsChanged;

    /// <summary>Names of scalar fields whose value differs from the loaded data.</summary>
    public IEnumerable<string> ChangedFields => OriginalFields is null ? [] :
        Info.Fields.Where(f => f.Values is [byte[] b] && OriginalFields.TryGetValue(f.Def.Name, out var o) && !o.AsSpan().SequenceEqual(b))
                   .Select(f => f.Def.Name);
    private bool FieldsChanged => ChangedFields.Any(n => n is not ("mPosition" or "mAngle"));
    internal Dictionary<string, byte[]>? OriginalFields { get; set; }
    public bool SpawnsAtStart => SpawnRefs.Any(r => r.IsStart);
    internal List<SpawnReference> SpawnRefs { get; } = [];
    /// <summary>The spawn tables (FSM files) that list this placement.</summary>
    public IEnumerable<string> SpawnTables => SpawnRefs.Select(r => r.FsmName);
    public IEnumerable<string> References => SpawnRefs.Select(r => r.Describe());
    public string DisplayName => $"{UnitClass} [{GroupName} #{RecordIndex}]";
}

/// <summary>An XFS resource (rLayout or rAIFSM) from the stage archive, decoded and editable.</summary>
public sealed class LayoutResource
{
    public required ArcEntry Entry { get; init; }
    public required XfsDocument Document { get; init; }
    public required byte[] OriginalBytes { get; init; }
    /// <summary>True when the resource comes from the stage's Sub archive (sNNNSub.arc, Reunion "mercedc" data).</summary>
    public bool InSub { get; init; }
    /// <summary>True for a resource the editor creates (not in the original archive); it is appended to the archive.</summary>
    public bool IsNew { get; init; }
    public bool IsDirty => !Document.Serialize().AsSpan().SequenceEqual(OriginalBytes);
}

/// <summary>
/// One spawn record (class with mType/mNo0/mNo1) inside an AI FSM parameter: StartEmSet's EnemySet list,
/// EmSetArea stock lists, BossEmSet, … <see cref="Node"/> is the live object inside <see cref="Container"/>.
/// </summary>
public sealed class SpawnReference
{
    public required LayoutResource Fsm { get; init; }
    public required string ParamName { get; init; }
    public required XfsObject Node { get; init; }
    public required List<object?> Container { get; init; }
    public int Type => (int)(Node.GetInteger("mType") ?? -1);
    public int No0 => (int)(Node.GetInteger("mNo0") ?? -1);
    public int No1 => (int)(Node.GetInteger("mNo1") ?? -1);
    public string FsmName => Fsm.Entry.Path[(Fsm.Entry.Path.LastIndexOf('\\') + 1)..];
    public bool IsStart => FsmName.Equals("StartEmSet", StringComparison.OrdinalIgnoreCase);
    public string Describe() => $"{FsmName}:{ParamName} (type {Type})";
}

/// <summary>
/// A stage opened from an installed game archive: geometry, layout resources and their relationships.
/// </summary>
public sealed class StageDocument
{
    public required string StageId { get; init; }
    public required string ArchivePath { get; init; }
    public required string ArchiveSha256 { get; init; }
    public required ArcArchive Archive { get; init; }
    /// <summary>
    /// The stage's Sub archive (sNNNSub.arc next to sNNN.arc) when present. On Mercenaries maps it holds the
    /// "mercedc" variant: the Reunion encounter (layouts, FSMs, area tables). Null when absent.
    /// </summary>
    public ArcArchive? SubArchive { get; private set; }
    public string? SubArchivePath { get; private set; }
    public string? SubArchiveSha256 { get; private set; }
    public static string SubArchiveName(string stageId) => stageId + "Sub.arc";
    public List<LayoutResource> Layouts { get; } = [];
    public List<LayoutResource> Fsms { get; } = [];
    public List<PlacedEntity> Entities { get; } = [];
    public List<SpawnReference> SpawnReferences { get; } = [];
    public List<SpawnGroup> SpawnGroups { get; } = [];
    /// <summary>Area-table resources (type 0x65B275E5: *_fsm, *_sce, *_noitem) and the trigger areas they hold.</summary>
    public List<LayoutResource> AreaTables { get; } = [];
    public List<TriggerArea> TriggerAreas { get; } = [];
    /// <summary>Kill-count conditions in the FSMs (boss timing).</summary>
    public List<KillTrigger> KillTriggers { get; } = [];
    public List<string> Warnings { get; } = [];
    public IReadOnlyList<string> Variants => Entities.Select(e => e.Variant).Distinct().Order().ToList();

    private static readonly Regex EmFile = new(@"_em(\d\d)$", RegexOptions.IgnoreCase);

    /// <param name="subArchivePath">Sub archive to read; null = sNNNSub.arc next to the stage archive if it exists, "" = none.</param>
    public static StageDocument Open(string archivePath, string stageId, string? subArchivePath = null)
    {
        byte[] bytes = File.ReadAllBytes(archivePath);
        var arc = ArcArchive.Parse(bytes);
        var doc = new StageDocument
        {
            StageId = stageId, ArchivePath = archivePath,
            ArchiveSha256 = ArcIntegrity.Sha256Hex(bytes), Archive = arc,
        };
        var sources = new List<(ArcArchive Arc, bool Sub)> { (arc, false) };
        subArchivePath ??= Path.Combine(Path.GetDirectoryName(Path.GetFullPath(archivePath))!, SubArchiveName(stageId));
        if (subArchivePath.Length > 0 && File.Exists(subArchivePath))
        {
            try
            {
                byte[] sb = File.ReadAllBytes(subArchivePath);
                doc.SubArchive = ArcArchive.Parse(sb);
                doc.SubArchivePath = subArchivePath;
                doc.SubArchiveSha256 = ArcIntegrity.Sha256Hex(sb);
                sources.Add((doc.SubArchive, true));
            }
            catch (Exception ex) when (ex is IOException or ArcFormatException or InvalidDataException or UnauthorizedAccessException)
            { doc.Warnings.Add($"{SubArchiveName(stageId)}: not loaded ({ex.Message})"); }
        }
        string softPrefix = $@"stage\{stageId}\soft\";
        foreach (var (src, inSub) in sources)
        foreach (var e in src.Entries.Where(e => e.TypeHash == ResourceTypes.Layout &&
                                                 e.Path.StartsWith(softPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            byte[] data = src.Extract(e);
            XfsDocument xfs;
            try { xfs = XfsDocument.Parse(data); }
            catch (XfsFormatException ex) { doc.Warnings.Add($"{e.Path}: {ex.Message}"); continue; }
            var res = new LayoutResource { Entry = e, Document = xfs, OriginalBytes = data, InSub = inSub };
            doc.Layouts.Add(res);
            doc.AddEntities(res, stageId);
        }
        foreach (var (src, inSub) in sources)
        foreach (var e in src.Entries.Where(e => e.TypeHash == ResourceTypes.AiFsm &&
                                                 e.Path.StartsWith(softPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            byte[] data = src.Extract(e);
            try
            {
                var res = new LayoutResource { Entry = e, Document = XfsDocument.Parse(data), OriginalBytes = data, InSub = inSub };
                doc.Fsms.Add(res);
                doc.ReadSpawnReferences(res);
                doc.ReadSpawnGroups(res, stageId);
            }
            catch (XfsFormatException ex) { doc.Warnings.Add($"{e.Path}: {ex.Message}"); }
        }
        foreach (var (src, inSub) in sources)
        foreach (var e in src.Entries.Where(e => e.TypeHash == Stage.TriggerAreas.AreaTableType &&
                                                 e.Path.StartsWith(softPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            byte[] data = src.Extract(e);
            if (!XfsDocument.IsXfs(data)) continue;
            try
            {
                var res = new LayoutResource { Entry = e, Document = XfsDocument.Parse(data), OriginalBytes = data, InSub = inSub };
                doc.AreaTables.Add(res);
                doc.TriggerAreas.AddRange(Stage.TriggerAreas.Read(e.Path, res.Document, res));
            }
            catch (XfsFormatException ex) { doc.Warnings.Add($"{e.Path}: {ex.Message}"); }
        }
        foreach (var r in doc.SpawnReferences) doc.Link(r, warn: true);
        foreach (var fsm in doc.Fsms)
        {
            string rel = fsm.Entry.Path[softPrefix.Length..];
            int slash = rel.IndexOf((char)92);
            doc.KillTriggers.AddRange(KillTrigger.Read(fsm, slash > 0 && !rel[..slash].Equals("fsm", StringComparison.OrdinalIgnoreCase) ? rel[..slash] : "(root)", doc.SpawnReferences));
        }
        doc.FindStoryScript();
        doc.Lighting = StageLighting.Load(arc, stageId, doc.Warnings);
        // Player starts live in CoreResource.arc next to the stage archive (M11).
        string core = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(archivePath))!, PlayerStartSet.ArchiveName);
        if (File.Exists(core))
        {
            try { doc.PlayerStarts = PlayerStartSet.Load(core, stageId); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArcFormatException or XfsFormatException or UnauthorizedAccessException)
            { doc.Warnings.Add($"{PlayerStartSet.ArchiveName}: player starts not loaded ({ex.Message})"); }
        }
        return doc;
    }

    /// <summary>Adds a layout file the map did not have (IsNew) together with its records.</summary>
    public void AddNewLayout(LayoutResource res) { Layouts.Add(res); AddEntities(res, StageId); }

    private void AddEntities(LayoutResource res, string stageId)
    {
        var setInfos = res.Document.Root.Field("mSetInfos");
        if (setInfos is null) return;
        bool donorFile = IsStoryDonorFile(res.Entry.Path);
        for (int i = 0; i < setInfos.Values.Count; i++)
            if (setInfos.Values[i] is XfsObject rec && CreateEntity(res, rec, i, null) is { } ent)
            {
                // Record 0 of the editor's own enemy file is the hidden record new enemies are copied from (never listed).
                if (donorFile && i == 0) StoryDonor = ent;
                else Entities.Add(ent);
            }
    }

    // ---- Story maps without enemy files (2026-12-13) ----
    // Some story maps have no enemy layout file at all (s312 Underground Garden: its emset scripts list em00/em01, which
    // no archive holds), so there is no record to copy. The editor then adds its own file {id}_em9N (no game map uses
    // em90..em99; all archives checked) from a template layout (s114_em00 from the player's game) holding one record,
    // which is never listed by any script and is not shown; added enemies are copies of it, listed by the editor's script.
    // Not yet tested in game.

    /// <summary>Bytes of a story layout file to make <see cref="StoryDonor"/> from (EnemyTemplateLibrary.StoryLayout).</summary>
    public Func<byte[]?>? StoryLayoutTemplate { get; set; }

    /// <summary>The hidden record enemies are copied from on a story map without enemy files, once created or reopened.</summary>
    public PlacedEntity? StoryDonor { get; private set; }

    /// <summary>Diagnostics: file number for the editor's enemy file instead of the first free em90..em99.</summary>
    public int? StoryDonorFileNumber { get; set; } = int.TryParse(Environment.GetEnvironmentVariable("RE5_DONOR_FILE"), out var dn) ? dn : null; // diagnostic (5-1 tests)

    private bool IsStoryDonorFile(string path) =>
        Regex.IsMatch(path, $@"\\soft\\{Regex.Escape(StageId)}_em9\d$", RegexOptions.IgnoreCase)
        || (StoryDonorFileNumber is { } n && path.EndsWith($@"\soft\{StageId}_em{n:00}", StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a donor file can be made here: a story map with no enemy record, a trigger table and the template.</summary>
    // Off since 2026-12-14: the game ignores a layout file a map never had (M33, M34, M36), so enemies in it never appear.
    // Kept for diagnostics only (RE5_DONOR_FILE).
    public bool CanMakeStoryDonor => StoryDonorFileNumber is not null && StoryDonor is null && StoryLayoutTemplate is not null && HasTriggerTable
                                     && !Entities.Any(e => e.Variant == "(root)" && e.Kind == EntityKind.Enemy && !e.IsAdded);

    /// <summary>Creates the editor's enemy file with its hidden record (see above) and returns the record.</summary>
    public PlacedEntity EnsureStoryDonor()
    {
        if (StoryDonor is not null) return StoryDonor;
        var bytes = StoryLayoutTemplate?.Invoke() ?? throw new InvalidOperationException("The game's Public Assembly map (s114.arc) is needed to add enemies on this map and was not found.");
        var doc = XfsDocument.Parse(bytes);
        var list = doc.Root.Require("mSetInfos").Values;
        int keep = Math.Min(list.Count, int.TryParse(Environment.GetEnvironmentVariable("RE5_DONOR_KEEP"), out var dk) ? dk : 1); // diagnostic (5-1 tests)
        list.RemoveRange(keep, list.Count - keep);
        var used = SpawnReferences.Where(r => r.Type == 2).Select(r => r.No0).ToHashSet();
        int no = StoryDonorFileNumber ?? 90;
        while (StoryDonorFileNumber is null && no < 99 && (used.Contains(no) || Layouts.Any(l => l.Entry.Path.EndsWith($"_em{no}", StringComparison.OrdinalIgnoreCase)))) no++;
        var type = Layouts.FirstOrDefault()?.Entry.TypeHash ?? ResourceTypes.Layout;
        var res = new LayoutResource
        {
            Entry = new ArcEntry { Path = $@"stage\{StageId}\soft\{StageId}_em{no:00}", TypeHash = type, CompressedSize = 0, DecompressedSize = 0, Flags = 2, Offset = 0, Index = -1 },
            Document = doc, OriginalBytes = [], IsNew = true,
        };
        Layouts.Add(res);
        AddEntities(res, StageId);
        return StoryDonor ?? throw new InvalidOperationException("The template enemy record has no position.");
    }

    private PlacedEntity? CreateEntity(LayoutResource res, XfsObject rec, int index, string? duplicatedFrom)
    {
        // stage\s400\soft\<variant>\<file>
        string rel = res.Entry.Path[$@"stage\{StageId}\soft\".Length..];
        int slash = rel.IndexOf('\\');
        string variant = slash > 0 ? rel[..slash] : "(root)";
        string file = slash > 0 ? rel[(slash + 1)..] : rel;
        var kind = EmFile.IsMatch(file) ? EntityKind.Enemy
            : file.Contains("_Item", StringComparison.OrdinalIgnoreCase) ? EntityKind.Item
            : file.Contains("_ID", StringComparison.OrdinalIgnoreCase) ? EntityKind.Object
            : EntityKind.Other;
        var info = rec.Children("mpInfo").FirstOrDefault();
        if (info?.GetVector3("mPosition") is not { } pos) return null;
        var angle = info.GetVector3("mAngle") ?? Vector3.Zero;
        var ent = new PlacedEntity
        {
            Id = $"{res.Entry.Path}#{index}", Kind = kind, Variant = variant, SourceEntry = res.Entry.Path,
            GroupName = file, RecordIndex = index, InfoClass = rec.GetString("mInfoClass") ?? "?",
            Record = rec, Info = info, Resource = res, OriginalUnitClass = rec.GetString("mUnitClass") ?? "?",
            OriginalPosition = duplicatedFrom is null ? pos : new Vector3(float.NaN),
            OriginalAngle = angle, DuplicatedFrom = duplicatedFrom,
        };
        if (duplicatedFrom is null)
            ent.OriginalFields = info.Fields.Where(f => f.Values is [byte[]]).ToDictionary(f => f.Def.Name, f => ((byte[])f.Values[0]!).ToArray());
        foreach (var set in info.Children("mItemSet"))
            if (set.GetVector3("Pos") == pos && set.GetVector3("Ang") == angle) ent.TransformMirrors.Add(set);
        return ent;
    }

    /// <summary>Whether the enemy is in the stock list of a group that brings enemies in (FSM with mKeepEmNum).</summary>
    public bool InSpawnGroup(PlacedEntity e) => e.SpawnRefs.Any(r => SpawnGroups.Any(g => g.Stock.Contains(r)));

    /// <summary>Enemies in a spawn group's stock list (disabled ones are excluded).</summary>
    public IEnumerable<PlacedEntity> StockEntities(SpawnGroup g) => Entities.Where(e => e.SpawnRefs.Any(r => g.Stock.Contains(r)));

    private void ReadSpawnGroups(LayoutResource fsm, string stageId)
    {
        string rel = fsm.Entry.Path[$@"stage\{stageId}\soft\".Length..];
        int slash = rel.IndexOf('\\');
        string variant = slash > 0 ? rel[..slash] : "(root)";
        if (variant.Equals("fsm", StringComparison.OrdinalIgnoreCase)) variant = "(root)"; // story maps: soft\fsm\...
        string fsmName = fsm.Document.Root.GetString("mFSMName") ?? fsm.Entry.Path[(fsm.Entry.Path.LastIndexOf('\\') + 1)..];
        foreach (var param in fsm.Document.Root.Children("mFuncParamList"))
        {
            if (param.Field("mKeepEmNum") is null) continue;
            string name = param.GetString("mParamName") ?? "";
            var original = SpawnGroup.Settings.Select(st => param.Field(st.Field)).Where(f => f is { Values: [byte[]] })
                                     .ToDictionary(f => f!.Def.Name, f => ((byte[])f!.Values[0]!).ToArray());
            var g = new SpawnGroup
            {
                Id = $"{fsm.Entry.Path}#{name}", Variant = variant, FsmName = fsmName, ParamName = name,
                Fsm = fsm, Node = param, OriginalValues = original,
            };
            g.Stock.AddRange(SpawnReferences.Where(r => r.Fsm == fsm && r.ParamName == name));
            SpawnGroups.Add(g);
        }
    }

    private void ReadSpawnReferences(LayoutResource fsm)
    {
        foreach (var param in fsm.Document.Root.Children("mFuncParamList"))
        {
            string name = param.GetString("mParamName") ?? "";
            foreach (var holder in param.Descendants())
                foreach (var field in holder.Fields)
                    foreach (var v in field.Values)
                        if (v is XfsObject o && o.Field("mNo0") is not null && o.Field("mNo1") is not null && o.Field("mType") is not null)
                            SpawnReferences.Add(new SpawnReference { Fsm = fsm, ParamName = name, Node = o, Container = field.Values });
        }
    }

    /// <summary>
    /// Layout file a spawn reference points at. Verified for s400 StartEmSet:
    /// mNo0 = em## file number, mNo1 = index in that file's mSetInfos (12 records -> em00 #0..#11).
    /// </summary>
    private string TargetEntry(SpawnReference r)
    {
        // FSMs sit in <layout dir>\fsm\, \fsm\fix\ or (story maps) \fsm\em_add\ (2026-12-13: s114 em_add\em14_add lists
        // s114_em14 #0–#11; missing this left the group FSMs that bring story-map crowds in unlinked).
        string path = r.Fsm.Entry.Path;
        int fsmDir = path.LastIndexOf(@"\fsm\", StringComparison.OrdinalIgnoreCase);
        string dir = fsmDir >= 0 ? path[..fsmDir] : path[..path.LastIndexOf('\\')];
        return $@"{dir}\{StageId}_em{r.No0:00}";
    }

    private PlacedEntity? Link(SpawnReference r, bool warn)
    {
        // mType 2 = enemy layout (every StartEmSet/EmSetArea entry on s400, every em_add stock entry). Story-map FSMs also
        // hold mType 3 (mNo0 40, mNo1 up to 240: not enemy records) and 20/0 entries (2026-12-13, s114 OM_KILL, 1326).
        if (r.Type != 2) return null;
        string target = TargetEntry(r);
        var ent = Entities.FirstOrDefault(x => x.SourceEntry.Equals(target, StringComparison.OrdinalIgnoreCase) && x.RecordIndex == r.No1);
        if (ent is null) { if (warn) Warnings.Add($"{r.Fsm.Entry.Path} {r.ParamName}: no record em{r.No0:00} #{r.No1}"); return null; }
        ent.SpawnRefs.Add(r);
        return ent;
    }

    // ---- Story-map enemy scripts (2026-12-13) ----
    // Story maps bring enemies in through their own event scripts (AI FSMs), started by trigger boxes in sXXX_fsm.
    // In game: a record appended to a list the game sets all at once (s114 1320, execution crowd) appeared; records appended
    // to random crowd groups or late events were never seen. A script of the editor's own with a box over the whole map
    // stopped the game at once ("Failed open file ...\em2300.mod": the added type's model was not loaded yet when the script
    // ran on the first frame). So each spot where enemies are added gets its own script, a copy of a one-state
    // "EnemySet, Finish" FSM (s119 fsm\emset01, read from the player's game) listing those enemies, and a trigger box
    // around them (task 6 / boot 3 / detect 16, like the boxes that start em01..em03 on s119): they are set when the
    // player walks up to them, as the game's own enemies are.

    public const string StoryScriptPrefix = "axis_set";

    /// <summary>Half size of the trigger box around an added enemy (game units, about 1/100 m), and the reuse distance.</summary>
    public const float StoryBoxHalf = 600, StoryBoxHeight = 1200;

    /// <summary>Bytes of the template FSM for <see cref="StorySlot"/> (EnemyTemplateLibrary.StoryScript).</summary>
    public Func<byte[]?>? StoryScriptTemplate { get; set; }

    /// <summary>One editor script on a story map: the FSM, the list it sets, and the trigger box that starts it.</summary>
    public sealed class StoryScriptInfo
    {
        public required LayoutResource Fsm { get; init; }
        public required SpawnReference Slot { get; init; }
        public XfsObject? Box { get; set; }
        public List<object?>? BoxList { get; set; }
        /// <summary>The trigger box as an editable area (resize with SetAreaBoxCommand; saved in projects by its Id).</summary>
        public TriggerArea? Area { get; set; }
        /// <summary>Area mode: an always-loaded script (fsm\fix) that checks the box itself (AreaHit); the box names no script.</summary>
        public XfsObject? AreaHit { get; set; }
        public string Name => Fsm.Document.Root.GetString("mFSMName") ?? "";
        public bool Used => Slot.Container.Count > 0;
    }

    /// <summary>The trigger boxes of the editor's story-map scripts that currently start at least one added enemy.</summary>
    public IEnumerable<TriggerArea> StoryTriggers => _storyScripts.Where(s => s.Used && s.Area is not null).Select(s => s.Area!);

    /// <summary>Whether the area is the trigger box of one of the editor's story-map scripts.</summary>
    public bool IsStoryTrigger(TriggerArea a) => _storyScripts.Any(s => s.Area == a);

    /// <summary>The story trigger box an added enemy is set by, if any.</summary>
    public TriggerArea? StoryTriggerOf(PlacedEntity e) =>
        _storyScripts.FirstOrDefault(s => s.Used && e.SpawnRefs.Any(r => r.Fsm == s.Fsm))?.Area;

    /// <summary>The editor script's name an added enemy is set by (axis_setNN), if any.</summary>
    public string? StoryScriptOf(PlacedEntity e) => _storyScripts.FirstOrDefault(s => e.SpawnRefs.Any(r => r.Fsm == s.Fsm))?.Name;

    private static TriggerArea MakeStoryArea(LayoutResource table, XfsObject box, string name, int index)
    {
        var s = box.Children("Shape").First();
        var orig = TriggerArea.BoxFields.Select(f => s.Field(f)).Where(f => f is { Values: [byte[]] })
                                        .ToDictionary(f => f!.Def.Name, f => ((byte[])f!.Values[0]!).ToArray());
        return new TriggerArea
        {
            Id = $"{table.Entry.Path}#{name}", EntryPath = table.Entry.Path, Variant = "(root)", Table = table.Entry.Path[(table.Entry.Path.LastIndexOf('\\') + 1)..],
            Index = index, TaskType = TriggerArea.TaskStartFsm, Fsms = [name], Resource = table, Shape = s, OriginalValues = orig,
        };
    }

    private readonly List<StoryScriptInfo> _storyScripts = [];

    /// <summary>Whether this FSM is one of the editor's own story-map scripts.</summary>
    public bool IsStoryScript(LayoutResource fsm) => _storyScripts.Any(s => s.Fsm == fsm);

    private void FindStoryScript()
    {
        foreach (var f in Fsms.Where(f => f.Document.Root.GetString("mFSMName")?.StartsWith(StoryScriptPrefix, StringComparison.Ordinal) == true))
        {
            string name = f.Document.Root.GetString("mFSMName")!;
            var r = SpawnReferences.FirstOrDefault(x => x.Fsm == f);
            if (r is null) continue;
            var info = new StoryScriptInfo { Fsm = f, Slot = new SpawnReference { Fsm = f, ParamName = r.ParamName, Node = r.Node.DeepClone(), Container = r.Container } };
            foreach (var t in AreaTables)
                if (t.Document.Root.Field("mArray")?.Values.FirstOrDefault() is XfsObject arr && arr.Field("mpArray") is { } list)
                    foreach (var o in list.Values.OfType<XfsObject>())
                        if (o.Descendants().Any(d => d.GetString("mFSMName") == name))
                        {
                            info.Box = o; info.BoxList = list.Values;
                            // Builds before 2026-12-13 could name the FSM in Arg.mFSM only, which the game ignores: repair.
                            if (!o.Children("Arg").SelectMany(g => g.Children("mFSMList")).SelectMany(l => l.Descendants()).Any(n => n.GetString("mFSMName") == name))
                                SetBoxFsm(o, name);
                            var area = MakeStoryArea(t, o, name, list.Values.IndexOf(o));
                            // Reopened from a build: the box as built is the starting size (no edit pending).
                            info.Area = area; TriggerAreas.Add(area);
                        }
            if (info.Box is null && f.Document.Root.Descendants().FirstOrDefault(d => d.GetString("mParamName") is { } pn && d.Field("AreaHit") is not null) is { } ah
                && ah.Children("AreaHit").FirstOrDefault() is { } hit && StoryBoxTable() is { } tbl)
            {
                var list = ((XfsObject)tbl.Document.Root.Require("mArray").Values[0]!).Require("mpArray").Values;
                int no = (int)(hit.GetInteger("mNo") ?? -1);
                if (no >= 0 && no < list.Count && list[no] is XfsObject o)
                {
                    info.Box = o; info.BoxList = list; info.AreaHit = hit;
                    info.Area = MakeStoryArea(tbl, o, name, no); TriggerAreas.Add(info.Area);
                }
            }
            _storyScripts.Add(info);
        }
    }

    // ---- Area mode (2026-12-13) ----
    // docs/STORY_TRIGGERS.md: a box that starts a script worked on 1-1 and 2-2, which start their own enemies that way,
    // and did nothing on 3-1 and 5-1, which never do. There the game's own way is an always-loaded script (fsm\fix)
    // whose first state runs AreaHit on a numbered box (task 6, number = its place in sXXX_fsm) and moves on when the
    // player is inside (condition 16 over the script's own free flags), e.g. s107 fix\killbat_2 (area check, then
    // EnemySet + Finish). The editor uses that form, copied from the player's s107, on maps that never start enemies
    // from a box. Not yet tested in game.

    /// <summary>Bytes of the area-check script template (EnemyTemplateLibrary.StoryAreaScript).</summary>
    public Func<byte[]?>? StoryAreaScriptTemplate { get; set; }

    /// <summary>Whether the map itself starts enemies from boxes (a box names a live script that sets enemies).</summary>
    public bool StartsEnemiesFromBoxes
    {
        get
        {
            // Boxes that start a script when the player walks in: task 6, boot 3 (boot 5 on s200 is a tutorial prompt).
            var named = AreaTables.SelectMany(t => t.Document.Root.Descendants())
                                  .Where(o => o.Field("Param") is not null && o.Children("Param").Any(pr => pr.GetInteger("mTaskType") == 6 && pr.GetInteger("mBootType") == 3))
                                  .SelectMany(o => o.Descendants()).Where(d => d.Field("mFSMList") is not null)
                                  .SelectMany(d => d.Children("mFSMList").SelectMany(l => l.Descendants())).Select(n => n.GetString("mFSMName"))
                                  .Where(n => !string.IsNullOrEmpty(n) && !n!.StartsWith(StoryScriptPrefix, StringComparison.Ordinal)).ToHashSet();
            return Fsms.Any(f => named.Contains(f.Document.Root.GetString("mFSMName")) && SpawnReferences.Any(r => r.Fsm == f && r.Type == 2) && !Dormant(f));
        }
    }

    /// <summary>A script that begins in a state with only Finish and no way out (switched off, e.g. s312 emset00).</summary>
    private static bool Dormant(LayoutResource f)
    {
        var root = f.Document.Root;
        var init = root.Children("mStateList").FirstOrDefault(s => s.GetString("mStateName") == root.GetString("mInitialStateName"));
        return init is not null && !init.Children("mTransitionList").Any()
               && init.Children("mActionList").All(a => a.GetString("mActionName") == "Finish");
    }

    private LayoutResource? StoryBoxTable() =>
        AreaTables.FirstOrDefault(t => t.Entry.Path.EndsWith($@"\{StageId}_fsm", StringComparison.OrdinalIgnoreCase) && !t.InSub);

    /// <summary>
    /// The list of an editor script whose trigger box is around <paramref name="position"/> (created on first use). Pass it
    /// as the "into" table of <see cref="DuplicateInto"/> / <see cref="ImportInto"/>. Each script sets its enemies when the
    /// player walks into its box, which is around the enemies, like the game's own boxes (e.g. s119 em01..em03).
    /// </summary>
    public SpawnReference StorySlot(Vector3 position, string? scriptName = null)
    {
        // A project names the script each enemy was in; otherwise an enemy placed inside an existing editor box joins it.
        var near = scriptName is not null ? _storyScripts.FirstOrDefault(s => s.Name == scriptName)
                 : _storyScripts.FirstOrDefault(s => s.Area is { } a && a.Contains(position + new Vector3(0, 1, 0)));
        if (near is not null) { SyncStoryBoxes(); return near.Slot; }
        bool areaMode = !StartsEnemiesFromBoxes;
        var bytes = areaMode
            ? StoryAreaScriptTemplate?.Invoke() ?? throw new InvalidOperationException("The game's Mines map (s107.arc) is needed to add enemies on this map and was not found.")
            : StoryScriptTemplate?.Invoke() ?? throw new InvalidOperationException("The game's Train Station map (s119.arc) is needed to add enemies on story maps and was not found.");
        var fsm = XfsDocument.Parse(bytes);
        int no = 0;
        while (Fsms.Any(f => f.Document.Root.GetString("mFSMName") == $"{StoryScriptPrefix}{no:00}")) no++;
        string name = scriptName ?? $"{StoryScriptPrefix}{no:00}";
        fsm.Root.SetString("mFSMName", name);
        var param = fsm.Root.Children("mFuncParamList").First(p => p.Field("mSetList") is not null);
        if (areaMode && param.Field("mActType") is not null) param.SetInteger("mActType", 1); // set (the template removes)
        var holder = param.Descendants().First(o => o.Field("mpArray") is { } f && f.Values.Any(v => v is XfsObject x && x.Field("mNo0") is not null));
        var refs = holder.Require("mpArray").Values;
        var node = (XfsObject)refs[0]!;
        refs.Clear();
        uint type = Fsms.FirstOrDefault()?.Entry.TypeHash ?? ResourceTypes.AiFsm;
        var res = new LayoutResource
        {
            Entry = new ArcEntry { Path = areaMode ? $@"stage\{StageId}\soft\fsm\fix\{name}" : $@"stage\{StageId}\soft\fsm\{name}", TypeHash = type, CompressedSize = 0, DecompressedSize = 0, Flags = 2, Offset = 0, Index = -1 },
            Document = fsm, OriginalBytes = [], IsNew = true,
        };
        Fsms.Add(res);
        var info = new StoryScriptInfo { Fsm = res, Slot = new SpawnReference { Fsm = res, ParamName = param.GetString("mParamName") ?? "", Node = node, Container = refs } };
        CreateStoryBox(info, areaMode ? null : name, position);
        if (areaMode)
        {
            // AreaHit on the box (task 6, its place in the table), players as the target, the script's free flag 0.
            var ah = fsm.Root.Children("mFuncParamList").First(p => p.Field("AreaHit") is not null);
            info.AreaHit = ah.Children("AreaHit").First();
            info.AreaHit.SetInteger("mTaskType", TriggerArea.TaskStartFsm);
            ah.SetInteger("mFlagNo", 0);
            if (ah.Field("mTargetCheckType") is not null) ah.SetInteger("mTargetCheckType", 1);
            var targets = ah.Descendants().First(o => o.Field("mpArray") is { } f && f.Values.Any(v => v is XfsObject x && x.Field("mNo0") is not null)).Require("mpArray").Values;
            var proto = (XfsObject)targets.First(v => v is XfsObject)!;
            targets.Clear();
            foreach (int p in new[] { 0, 1 })
            {
                var t = proto.DeepClone();
                t.SetInteger("mType", 1); t.SetInteger("mNo0", p); t.SetInteger("mNo1", -1);
                targets.Add(t);
            }
        }
        _storyScripts.Add(info);
        SyncStoryBoxes();
        return info.Slot;
    }

    /// <summary>Whether the map has a trigger box table (sXXX_fsm) with a box to copy; s111 and s205 have none.</summary>
    public bool HasTriggerTable => AreaTables.Any(t => t.Entry.Path.EndsWith($@"\{StageId}_fsm", StringComparison.OrdinalIgnoreCase) && !t.InSub
        && t.Document.Root.Descendants().Any(d => d.Field("Box.mSetPos0") is not null));

    /// <summary>Makes the box start only <paramref name="name"/>, through Arg.mFSMList (see CreateStoryBox).</summary>
    private static void SetBoxFsm(XfsObject box, string name)
    {
        foreach (var n in box.Descendants().Where(d => d.Field("mFSMName") is not null)) n.SetString("mFSMName", "");
        var arg = box.Children("Arg").First();
        var fsmList = arg.Children("mFSMList").First();
        var listArr = fsmList.Require("mpArray").Values;
        if (listArr.OfType<XfsObject>().FirstOrDefault() is { } entry)
        {
            while (listArr.Count > 1) listArr.RemoveAt(listArr.Count - 1);
        }
        else
        {
            entry = arg.Children("mFSM").First().DeepClone();
            listArr.Add(entry);
        }
        entry.SetString("mFSMName", name);
    }

    private void CreateStoryBox(StoryScriptInfo info, string? name, Vector3 at)
    {
        var table = AreaTables.FirstOrDefault(t => t.Entry.Path.EndsWith($@"\{StageId}_fsm", StringComparison.OrdinalIgnoreCase) && !t.InSub)
                    ?? throw new InvalidOperationException("This map has no trigger box table, so added enemies cannot be started.");
        var list = ((XfsObject)table.Document.Root.Require("mArray").Values[0]!).Require("mpArray").Values;
        var boxes = list.OfType<XfsObject>().Where(o => o.Descendants().Any(d => d.Field("Box.mSetPos0") is not null)).ToList();
        // Prefer a box that starts an FSM through its mFSMList (the form every game emset box uses).
        bool StartsFsm(XfsObject o) => o.Descendants().Any(d => d.Field("mFSMList") is not null
            && d.Children("mFSMList").SelectMany(l => l.Descendants()).Any(n => !string.IsNullOrEmpty(n.GetString("mFSMName"))));
        var src = boxes.FirstOrDefault(o => StartsFsm(o) && o.Descendants().Any(d => d.GetInteger("mBootType") == 3 && d.GetInteger("mTaskType") == 6))
                  ?? boxes.FirstOrDefault(o => o.Descendants().Any(d => d.GetInteger("mBootType") == 3 && d.GetInteger("mTaskType") == 6)) ?? boxes.FirstOrDefault()
                  ?? throw new InvalidOperationException("This map has no trigger box to copy, so added enemies cannot be started.");
        var box = src.DeepClone();
        foreach (var p in box.Descendants().Where(d => d.Field("mBootType") is not null))
        {
            p.SetInteger("mTaskType", 6); p.SetInteger("mBootType", 3); p.SetInteger("mDetectAttr", 16);
            if (p.Field("mSceNo") is not null) p.SetInteger("mSceNo", 99999);
        }
        float x0 = at.X - StoryBoxHalf, x1 = at.X + StoryBoxHalf, z0 = at.Z - StoryBoxHalf, z1 = at.Z + StoryBoxHalf, y0 = at.Y - StoryBoxHeight / 2;
        var shape = box.Descendants().First(d => d.Field("Box.mSetPos0") is not null);
        shape.SetVector3("Box.mSetPos0", new(x0, y0, z1)); shape.SetVector3("Box.mSetPos1", new(x1, y0, z1));
        shape.SetVector3("Box.mSetPos2", new(x1, y0, z0)); shape.SetVector3("Box.mSetPos3", new(x0, y0, z0));
        shape.Require("Box.mPosY").Values[0] = BitConverter.GetBytes(y0);
        shape.Require("Box.mHeight").Values[0] = BitConverter.GetBytes(StoryBoxHeight);
        // The FSM to start goes in Arg.mFSMList (in game, 2026-12-13: a box naming the FSM only in Arg.mFSM, copied from a
        // s119 box whose list was empty, never started it; s114's box, copied from one with a list entry, did).
        if (name is not null) SetBoxFsm(box, name);
        else
        {
            // Area mode: a plain numbered box (names no script), like the game's areas on s200.
            foreach (var n in box.Descendants().Where(d => d.Field("mFSMName") is not null)) n.SetString("mFSMName", "");
            foreach (var l in box.Children("Arg").SelectMany(a => a.Children("mFSMList"))) l.Require("mpArray").Values.Clear();
        }
        info.Box = box; info.BoxList = list;
        info.Area = MakeStoryArea(table, box, info.Name, list.Count);
        TriggerAreas.Add(info.Area);
    }

    /// <summary>A script and its box are only written while the script lists at least one enemy.</summary>
    private void SyncStoryBoxes()
    {
        foreach (var s in _storyScripts.Where(s => s.Box is not null && s.BoxList is not null))
        {
            bool present = s.BoxList!.Contains(s.Box);
            if (s.Used && !present) s.BoxList.Add(s.Box);
            else if (!s.Used && present) s.BoxList.Remove(s.Box);
        }
        // Area mode: the script names its box by its place in the table, which moves when an earlier box is left out.
        foreach (var s in _storyScripts.Where(s => s.AreaHit is not null && s.BoxList is not null && s.Box is not null))
            if (s.BoxList!.IndexOf(s.Box) is var i and >= 0) s.AreaHit!.SetInteger("mNo", i);
    }

    private bool UnusedStoryScript(LayoutResource l) => l.IsNew && _storyScripts.Any(s => s.Fsm == l && !s.Used);

    // ---- Structural edits (called by commands in RE5Editor.Core.Editing) ----

    /// <summary>
    /// True when a copy of <paramref name="source"/> would land on a record index that some table already points at.
    /// Copies are appended to the source's layout file, so the new index is the file's record count; story maps have
    /// table entries for records that do not exist (2026-12-13: s114 FSMs 1320, 1326, 1360_remove and OM_KILL name
    /// s114_em00 #13–#28, past its 13 records). A copy there would be picked up by those unrelated events, so such
    /// files are not used for copies.
    /// </summary>
    public bool NextIndexClaimed(PlacedEntity source)
    {
        int idx = source.Resource.Document.Root.Require("mSetInfos").Values.Count;
        if (StoryDonorFileNumber is not null && source == StoryDonor) return false; // diagnostics: chosen file number
        return SpawnReferences.Any(r => r.Type == 2 && r.No1 == idx && TargetEntry(r).Equals(source.SourceEntry, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Whether a placement can be copied: enemies (spawn records are copied too), items (cSetInfoItem) and plain
    /// placed objects (cSetInfoInsModel: barrels, crates, time bonuses...). Item and object layouts are not referenced
    /// by index from any other resource (checked on s400–s407: FSMs only point at em layouts; s400_sce/_noitem/_fsm are
    /// area boxes), so appending a record shifts nothing. Ladders and other special objects are excluded.
    /// </summary>
    public static bool CanDuplicate(PlacedEntity e) =>
        e.Kind == EntityKind.Enemy
        || (e.Kind == EntityKind.Item && e.InfoClass == "cSetInfoItem")
        || (e.Kind == EntityKind.Object && e.InfoClass == "cSetInfoInsModel");

    /// <summary>
    /// Appends a copy of a record to the same layout file. For enemies, also adds a matching spawn record next to
    /// every spawn record that references the source, so the copy spawns under the same conditions.
    /// </summary>
    /// <summary>
    /// Copies a placement and lists the copy in another spawn table (<paramref name="into"/>'s), instead of the
    /// source's own tables. The new spawn record is a copy of a record already in the target table (each XFS file has
    /// its own class table, so nodes are never moved between files), with mType/mNo0 taken from the source's own
    /// spawn record and mNo1 = the copy's index. So e.g. a boss can be added to StartEmSet. Undo with <see cref="RemoveAdded"/>.
    /// </summary>
    public PlacedEntity DuplicateInto(PlacedEntity source, SpawnReference into) => DuplicateInto(source, into, null);

    /// <summary>
    /// A record of a kind this layout file does not have (e.g. Chainsaw Majini, cSetInfoEm22, on Public Assembly): a copy of
    /// <paramref name="donor"/>'s record (an enemy record in a layout file of this mode, for the outer record and the spawn
    /// entry), whose set-info is replaced by a copy of <paramref name="foreignInfo"/> (an original record of the type on another
    /// stage) with its class added to the file's class table. Placement fields come from the donor. Listed in <paramref name="into"/>.
    /// </summary>
    public PlacedEntity ImportInto(PlacedEntity donor, SpawnReference into, string unit, string infoClass, XfsObject foreignInfo) =>
        DuplicateInto(donor, into, ImportTransform(donor, unit, infoClass, foreignInfo));

    /// <summary>
    /// Story maps (no start list): like <see cref="ImportInto"/>, but the copy keeps every spawn-table entry the donor has
    /// (the map's event tables), so it is brought in, counted and removed with the donor. Undo with <see cref="RemoveAdded"/>.
    /// </summary>
    public PlacedEntity ImportWithTables(PlacedEntity donor, string unit, string infoClass, XfsObject foreignInfo) =>
        DuplicateEntity(donor, ImportTransform(donor, unit, infoClass, foreignInfo));

    private Action<XfsObject> ImportTransform(PlacedEntity donor, string unit, string infoClass, XfsObject foreignInfo) =>
        clone =>
        {
            var doc = donor.Resource.Document;
            var info = Rehome(foreignInfo, doc);
            foreach (var f in info.Fields.Where(f => PlacementFields.Contains(f.Def.Name)))
                if (donor.Info.Field(f.Def.Name) is { } d && d.Def.Type == f.Def.Type && d.Values.Count == f.Values.Count)
                    for (int i = 0; i < f.Values.Count; i++) f.Values[i] = XfsField.CloneValue(d.Values[i]);
            clone.Require("mpInfo").Values[0] = info;
            clone.SetString("mInfoClass", infoClass);
            clone.SetString("mUnitClass", unit);
        };

    /// <summary>A copy of an object from another XFS file, with its class (and those of nested objects) added to <paramref name="doc"/>'s table.</summary>
    private static XfsObject Rehome(XfsObject o, XfsDocument doc) =>
        new(doc.AddClass(o.Class), o.Class, o.Fields.Select(f => new XfsField(f.Def, f.Values.Select(v => v is XfsObject x ? Rehome(x, doc) : XfsField.CloneValue(v)).ToList())).ToList());

    private PlacedEntity DuplicateInto(PlacedEntity source, SpawnReference into, Action<XfsObject>? transform)
    {
        if (!CanDuplicate(source)) throw new InvalidOperationException($"{source.DisplayName} ({source.InfoClass}) cannot be duplicated.");
        var template = source.SpawnRefs.FirstOrDefault();
        int fileNo = template?.No0 ?? (int.TryParse(source.GroupName[(source.GroupName.LastIndexOf("_em", StringComparison.OrdinalIgnoreCase) + 3)..], out var n) ? n
                     : throw new InvalidOperationException($"{source.DisplayName} is not in any spawn table."));
        var list = source.Resource.Document.Root.Require("mSetInfos").Values;
        var clone = source.Record.DeepClone();
        transform?.Invoke(clone);
        list.Add(clone);
        var ent = CreateEntity(source.Resource, clone, list.Count - 1, source.Id)
                  ?? throw new InvalidOperationException("Copied record has no position.");
        Entities.Add(ent);
        var node = into.Node.DeepClone();
        node.SetInteger("mType", template?.Node.GetInteger("mType") ?? 2);
        node.SetInteger("mNo0", fileNo);
        node.SetInteger("mNo1", ent.RecordIndex);
        into.Container.Add(node);
        var nr = new SpawnReference { Fsm = into.Fsm, ParamName = into.ParamName, Node = node, Container = into.Container };
        SpawnReferences.Add(nr);
        ent.SpawnRefs.Add(nr);
        SyncStock(nr, true);
        return ent;
    }

    public PlacedEntity DuplicateEntity(PlacedEntity source) => DuplicateEntity(source, null);

    private PlacedEntity DuplicateEntity(PlacedEntity source, Action<XfsObject>? transform)
    {
        if (!CanDuplicate(source)) throw new InvalidOperationException($"{source.DisplayName} ({source.InfoClass}) cannot be duplicated.");
        var list = source.Resource.Document.Root.Require("mSetInfos").Values;
        var clone = source.Record.DeepClone();
        transform?.Invoke(clone);
        list.Add(clone);
        var ent = CreateEntity(source.Resource, clone, list.Count - 1, source.Id)
                  ?? throw new InvalidOperationException("Copied record has no position.");
        Entities.Add(ent);
        foreach (var r in source.SpawnRefs.ToList())
        {
            var node = r.Node.DeepClone();
            node.SetInteger("mNo1", ent.RecordIndex);
            r.Container.Insert(r.Container.IndexOf(r.Node) + 1, node);
            var nr = new SpawnReference { Fsm = r.Fsm, ParamName = r.ParamName, Node = node, Container = r.Container };
            SpawnReferences.Add(nr);
            ent.SpawnRefs.Add(nr);
            SyncStock(nr, true);
        }
        return ent;
    }

    /// <summary>A copy of a record in no spawn table (for <see cref="TransferSpawns"/>). Undo with <see cref="RemoveAdded"/>.</summary>
    public PlacedEntity AddUnlistedCopy(PlacedEntity source)
    {
        if (!CanDuplicate(source)) throw new InvalidOperationException($"{source.DisplayName} ({source.InfoClass}) cannot be duplicated.");
        var list = source.Resource.Document.Root.Require("mSetInfos").Values;
        var clone = source.Record.DeepClone();
        list.Add(clone);
        var ent = CreateEntity(source.Resource, clone, list.Count - 1, source.Id)
                  ?? throw new InvalidOperationException("Copied record has no position.");
        Entities.Add(ent);
        return ent;
    }

    /// <summary>
    /// Hands every spawn record of <paramref name="from"/> to <paramref name="to"/>: each record's mType/mNo0/mNo1 are set to
    /// name <paramref name="to"/> (mType/mNo0 as in <paramref name="to"/>'s source file's own spawn records, mNo1 = its index,
    /// as <see cref="DuplicateInto"/> does). Every place that named the old record (spawn, and e.g. the "is it dead" checks
    /// of the next boss) now names the new one. Returns the old values for <see cref="UndoTransferSpawns"/>.
    /// </summary>
    public List<(SpawnReference Ref, long Type, long No0, long No1)> TransferSpawns(PlacedEntity from, PlacedEntity to, long type, long no0)
    {
        var old = new List<(SpawnReference, long, long, long)>();
        foreach (var r in from.SpawnRefs.ToList())
        {
            old.Add((r, r.Type, r.No0, r.No1));
            r.Node.SetInteger("mType", type);
            r.Node.SetInteger("mNo0", no0);
            r.Node.SetInteger("mNo1", to.RecordIndex);
            from.SpawnRefs.Remove(r);
            to.SpawnRefs.Add(r);
        }
        to.TookSpawnsFrom = from.Id;
        return old;
    }

    public void UndoTransferSpawns(PlacedEntity from, PlacedEntity to, IReadOnlyList<(SpawnReference Ref, long Type, long No0, long No1)> old)
    {
        foreach (var (r, t, n0, n1) in old)
        {
            r.Node.SetInteger("mType", t);
            r.Node.SetInteger("mNo0", n0);
            r.Node.SetInteger("mNo1", n1);
            to.SpawnRefs.Remove(r);
            from.SpawnRefs.Add(r);
        }
        to.TookSpawnsFrom = null;
    }

    /// <summary>Reverses <see cref="DuplicateEntity"/>. Returns what <see cref="RestoreAdded"/> needs to put it back.</summary>
    public List<(SpawnReference Ref, int Index)> RemoveAdded(PlacedEntity ent)
    {
        if (!ent.IsAdded) throw new InvalidOperationException("Only records added by the editor can be deleted.");
        var list = ent.Resource.Document.Root.Require("mSetInfos").Values;
        if (list.Count == 0 || !ReferenceEquals(list[^1], ent.Record))
            throw new InvalidOperationException("Added records must be removed in reverse order.");
        var removed = new List<(SpawnReference, int)>();
        foreach (var r in ent.SpawnRefs.ToList())
        {
            removed.Add((r, r.Container.IndexOf(r.Node)));
            r.Container.Remove(r.Node);
            SpawnReferences.Remove(r);
            SyncStock(r, false);
        }
        ent.SpawnRefs.Clear();
        list.RemoveAt(list.Count - 1);
        Entities.Remove(ent);
        return removed;
    }

    /// <summary>Puts back an entity removed by <see cref="RemoveAdded"/>, keeping object identity.</summary>
    public void RestoreAdded(PlacedEntity ent, IReadOnlyList<(SpawnReference Ref, int Index)> removed)
    {
        var list = ent.Resource.Document.Root.Require("mSetInfos").Values;
        if (list.Count != ent.RecordIndex) throw new InvalidOperationException("Layout record count changed; cannot restore.");
        list.Add(ent.Record);
        Entities.Add(ent);
        for (int i = removed.Count - 1; i >= 0; i--)
        {
            var (r, idx) = removed[i];
            r.Container.Insert(Math.Min(idx, r.Container.Count), r.Node);
            SpawnReferences.Add(r);
            ent.SpawnRefs.Add(r);
            SyncStock(r, true);
        }
    }

    /// <summary>Keeps <see cref="SpawnGroup.Stock"/> in step with spawn records added to or taken out of a group's table.</summary>
    private void SyncStock(SpawnReference r, bool add)
    {
        foreach (var g in SpawnGroups.Where(g => g.Fsm == r.Fsm && g.ParamName == r.ParamName))
            if (add) { if (!g.Stock.Contains(r)) g.Stock.Add(r); }
            else g.Stock.Remove(r);
    }

    /// <summary>
    /// Takes an enemy out of every spawn table (the record itself stays, so no other index shifts).
    /// In-game effect: Inferred (an unreferenced record should never be spawned); see docs/ENTITY_MAPPING.md.
    /// </summary>
    public List<(SpawnReference Ref, int Index)> DisableSpawns(PlacedEntity ent)
    {
        var removed = new List<(SpawnReference, int)>();
        foreach (var r in ent.SpawnRefs.ToList())
        {
            removed.Add((r, r.Container.IndexOf(r.Node)));
            r.Container.Remove(r.Node);
            ent.SpawnRefs.Remove(r);
            ent.DisabledReferences.Add(r);
            SyncStock(r, false);
        }
        return removed;
    }

    /// <summary>Restores what <see cref="DisableSpawns"/> removed, at the original list positions (reverse order of removal).</summary>
    public void EnableSpawns(PlacedEntity ent, IReadOnlyList<(SpawnReference Ref, int Index)> removed)
    {
        for (int i = removed.Count - 1; i >= 0; i--)
        {
            var (r, idx) = removed[i];
            r.Container.Insert(Math.Min(idx, r.Container.Count), r.Node);
            ent.DisabledReferences.Remove(r);
            ent.SpawnRefs.Add(r);
            SyncStock(r, true);
        }
    }

    /// <summary>
    /// Unit classes an entity may be switched to: classes already placed in the same variant of this stage
    /// (so their resources are known to be loaded there) that use the same set-info class (same record layout).
    /// </summary>
    public IReadOnlyList<string> ReplacementCandidates(PlacedEntity e) =>
        Entities.Where(x => x.Kind == e.Kind && x.InfoClass == e.InfoClass && x.Variant == e.Variant)
                .Select(x => x.OriginalUnitClass).Distinct().Order(StringComparer.Ordinal).ToList();

    /// <summary>
    /// Item id implied by an item unit class. Verified on all 2,668 Mercenaries item records (s400–s407):
    /// uWpXX -> 0x100 + XX, uItXXYY -> 0xXXYY.
    /// </summary>
    public static long? ItemIdFor(string unitClass)
    {
        var m = Regex.Match(unitClass, @"^u(Wp|It)([0-9a-fA-F]{2,4})$");
        if (!m.Success) return null;
        long v = Convert.ToInt64(m.Groups[2].Value, 16);
        return m.Groups[1].Value == "Wp" ? 0x100 + v : v;
    }

    /// <summary>
    /// Fields that describe where a record is, as opposed to what it is. Kept when an enemy's type changes;
    /// every other set-info field is taken from an original record of the new type (see <see cref="SetUnitClass"/>).
    /// </summary>
    public static readonly IReadOnlySet<string> PlacementFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "mName", "mParentName", "mParentNo", "mPosition", "mAngle", "mIsGoto", "mIsGotoAng", "mGotoPos", "mGotoAng",
    };

    /// <summary>An original record of the given type in the same variant, used as the template for a type change.</summary>
    public PlacedEntity? TypeTemplate(PlacedEntity e, string unitClass) =>
        Entities.FirstOrDefault(x => !x.IsAdded && x.Kind == e.Kind && x.InfoClass == e.InfoClass && x.Variant == e.Variant
                                     && x.OriginalUnitClass == unitClass);

    /// <summary>
    /// Changes the type. Items: mUnitClass + matching ItemId. Enemies: mUnitClass, and every non-placement field copied
    /// from an original record of the new type. Evidence (in-game test M3): changing only mUnitClass uEm10 -> uEm21
    /// produced a headless enemy; uEm10 records use mMontageNo 0xFFFFFFFF while uEm21 uses 0, and mLife/mArmId/
    /// mAttribute/mIsFindPL also differ by type.
    /// </summary>
    /// <summary>
    /// Type data for enemy types that are not in this variant: (unit class, set-info class) → the set-info of an original record
    /// of that type on another stage (<see cref="Analysis.EnemyTemplateLibrary"/>). Null = only types on this map.
    /// </summary>
    public Func<string, string, XfsObject?>? ExternalTemplate { get; set; }

    /// <summary>Whether <see cref="SetUnitClass"/> can give <paramref name="e"/> this type (a template exists here or elsewhere).</summary>
    public bool CanSetUnitClass(PlacedEntity e, string unitClass) =>
        e.Kind == EntityKind.Item || TypeTemplate(e, unitClass) is not null
        || (ExternalTemplate is not null && Analysis.EnemyTemplateLibrary.InfoClassesOf(unitClass).Contains(e.InfoClass));

    public void SetUnitClass(PlacedEntity e, string unitClass)
    {
        if (e.Kind == EntityKind.Item)
        {
            e.Record.SetString("mUnitClass", unitClass);
            if (ItemIdFor(unitClass) is { } id)
                foreach (var m in e.TransformMirrors) m.SetInteger("ItemId", id);
            return;
        }
        if (TypeTemplate(e, unitClass) is { } template)
        {
            e.Record.SetString("mUnitClass", unitClass);
            CopyFields(template.Info, e.Info, f => !PlacementFields.Contains(f));
            return;
        }
        var external = ExternalTemplate?.Invoke(unitClass, e.InfoClass)
                       ?? throw new InvalidOperationException($"No original {unitClass} record ({e.InfoClass}) in {e.Variant} or elsewhere in the game to copy type data from.");
        if (external.Class.Hash != e.Info.Class.Hash || external.Fields.Count != e.Info.Fields.Count) throw new InvalidOperationException($"{unitClass} type data has a different record layout.");
        e.Record.SetString("mUnitClass", unitClass);
        // From another stage: plain values only (nested objects belong to that file's class table; none in cSetInfoEm10/cSetInfoEnemy).
        CopyFields(external, e.Info, f => !PlacementFields.Contains(f), scalarOnly: true);
    }

    /// <summary>Snapshot of an entity's type-related state, for undo.</summary>
    public static List<XfsField> SnapshotInfo(PlacedEntity e) => e.Info.Fields.Select(f => f.Clone()).ToList();

    public static void RestoreInfo(PlacedEntity e, string unitClass, IReadOnlyList<XfsField> snapshot)
    {
        e.Record.SetString("mUnitClass", unitClass);
        if (e.Kind == EntityKind.Item)
        {
            // Item type changes only touch ItemId inside the mirrored item set; keep those objects in place.
            var id = snapshot.FirstOrDefault(f => f.Def.Name == "mItemSet")?.Values.OfType<XfsObject>().FirstOrDefault()?.GetInteger("ItemId");
            if (id is { } v) foreach (var m in e.TransformMirrors) m.SetInteger("ItemId", v);
            return;
        }
        var src = new XfsObject(e.Info.ClassIndex, e.Info.Class, snapshot.Select(f => f.Clone()).ToList());
        CopyFields(src, e.Info, _ => true);
    }

    private static void CopyFields(XfsObject from, XfsObject to, Func<string, bool> include, bool scalarOnly = false)
    {
        if (from.Fields.Count != to.Fields.Count) throw new InvalidOperationException("Records have different layouts.");
        for (int i = 0; i < to.Fields.Count; i++)
        {
            var t = to.Fields[i];
            if (t.Def.Name != from.Fields[i].Def.Name) throw new InvalidOperationException("Records have different layouts.");
            if (!include(t.Def.Name)) continue;
            if (scalarOnly && (t.Values.Any(v => v is not byte[]) || from.Fields[i].Values.Any(v => v is not byte[]))) continue;
            // Keep the XfsField object (and nested objects such as item sets) in place when nothing changes.
            var c = from.Fields[i].Clone();
            t.Values.Clear();
            t.Values.AddRange(c.Values);
        }
    }

    /// <summary>Player start positions from CoreResource.arc beside the stage archive; null when that file is absent.</summary>
    public PlayerStartSet? PlayerStarts { get; private set; }

    /// <summary>Fog and light settings (light link schedulers); null when the stage has none.</summary>
    public StageLighting? Lighting { get; private set; }

    public IEnumerable<LayoutResource> DirtyResources
    {
        get
        {
            SyncStoryBoxes();
            return Layouts.Concat(Fsms).Concat(AreaTables).Where(l => l.IsDirty && !UnusedStoryScript(l)
                && !(l.IsNew && StoryDonor?.Resource == l && l.Document.Root.Require("mSetInfos").Values.Count <= 1));
        }
    }

    /// <summary>Enemies the kill trigger's destination state brings in (e.g. the bosses).</summary>
    public IEnumerable<PlacedEntity> SpawnedBy(KillTrigger k) => Entities.Where(e => e.SpawnRefs.Any(k.Spawns.Contains));

    /// <summary>Trigger areas that start the given FSM (spawn group activation areas) in a variant.</summary>
    public IEnumerable<TriggerArea> AreasFor(SpawnGroup g) =>
        TriggerAreas.Where(a => a.Variant == g.Variant && a.TaskType == TriggerArea.TaskStartFsm && a.Fsms.Contains(g.FsmName, StringComparer.OrdinalIgnoreCase));

    /// <summary>Builds a new archive: modified resources re-serialized and recompressed, everything else preserved.</summary>
    public byte[] BuildArchive(out List<string> modifiedKeys)
    {
        var dirty = DirtyResources.Where(l => !l.InSub).ToDictionary(l => l.Entry.Key, l => l.Document.Serialize());
        foreach (var l in Lighting?.Links.Where(l => l.IsDirty) ?? []) dirty[l.Entry.Key] = l.Current.Data;
        modifiedKeys = dirty.Keys.ToList();
        var list = Archive.Entries.Select(e => dirty.TryGetValue(e.Key, out var d)
            ? ArcWriteEntry.Replace(e, d)
            : ArcWriteEntry.Preserve(Archive, e)).ToList();
        // New resources (the story-map enemy script) go after every original entry, so no original index moves.
        foreach (var n in DirtyResources.Where(l => l.IsNew && !l.InSub))
            list.Add(new ArcWriteEntry { Path = n.Entry.Path, TypeHash = n.Entry.TypeHash, Flags = n.Entry.Flags, Data = dirty[n.Entry.Key] });
        return ArcWriter.Build(list);
    }

    /// <summary>True when an edit touches the Sub archive (Reunion "mercedc" data).</summary>
    public bool SubIsDirty => DirtyResources.Any(l => l.InSub);

    /// <summary>Builds the Sub archive with its modified resources; null when there is no Sub archive.</summary>
    public byte[]? BuildSubArchive(out List<string> modifiedKeys)
    {
        modifiedKeys = [];
        if (SubArchive is null) return null;
        var dirty = DirtyResources.Where(l => l.InSub).ToDictionary(l => l.Entry.Key);
        modifiedKeys = dirty.Keys.ToList();
        var sub = SubArchive;
        var list = sub.Entries.Select(e => dirty.TryGetValue(e.Key, out var l)
            ? ArcWriteEntry.Replace(e, l.Document.Serialize())
            : ArcWriteEntry.Preserve(sub, e)).ToList();
        return ArcWriter.Build(list);
    }

    /// <summary>Sky domes: "sky", "sky_1" (s407), "*tenkyu*" (celestial sphere, s404). Name-based; Inferred (docs/STAGE_MAPPING.md).</summary>
    public static bool IsBackdropModel(string name) =>
        Regex.IsMatch(name, @"^sky(_\d+)?$|_sky$|tenkyu", RegexOptions.IgnoreCase);

    /// <summary>Sky / cloud texture names (sky, sora = sky, kumo = cloud, tenkyu = celestial sphere). Inferred from names.</summary>
    public static bool IsSkyTexture(string path) =>
        Regex.IsMatch(path[(path.LastIndexOf('\\') + 1)..], @"sky|sora|kumo|cloud|tenkyu", RegexOptions.IgnoreCase);

    /// <summary>Shadow-casting helper meshes (shadowmodel/shadowblock/shadowcast, kagemodel). Hidden by default; Inferred.</summary>
    public static bool IsShadowHelperModel(string name) =>
        Regex.IsMatch(name, @"shadow|syadow|kage", RegexOptions.IgnoreCase);

    /// <summary>Models left out of the scene by <see cref="LoadGeometry"/>, with the reason.</summary>
    public List<string> ExcludedModels { get; } = [];

    private static readonly Regex SceneryPath = new(@"stage\\s\d{3}\\scr\\[A-Za-z0-9_\\]+", RegexOptions.Compiled);

    public List<MeshGeometry> LoadGeometry(IProgress<string>? progress = null)
    {
        var meshes = new List<MeshGeometry>();
        ExcludedModels.Clear();
        string prefix = $@"stage\{StageId}\scr\";
        // The stage's scenery schedulers (stage\sNNN\scr\*) name the models the game draws by full path. Custom maps reuse
        // another stage's scenery this way (e.g. the Allyson mod: s403 draws stage\s102\scr\scr00\* from its own archive).
        var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var sch in Archive.Entries.Where(e => e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && e.TypeHash != ResourceTypes.Model))
        {
            byte[] d;
            try { d = Archive.Extract(sch); } catch (InvalidDataException) { continue; }
            foreach (Match m in SceneryPath.Matches(System.Text.Encoding.Latin1.GetString(d))) named.Add(m.Value);
        }
        var entries = Archive.Entries.Where(e => e.TypeHash == ResourceTypes.Model &&
                                                 (e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || named.Contains(e.Path))).ToList();
        // Models are read in parallel (the archive is in memory); results are gathered in archive order, so the
        // outcome is the same as reading them one by one.
        var read = new (MeshGeometry? Mesh, List<string>? Warn, string? Error)[entries.Count];
        Parallel.For(0, entries.Count, i =>
        {
            var e = entries[i];
            string name = e.Path[(e.Path.LastIndexOf('\\') + 1)..];
            if (IsBackdropModel(name)) return;
            try { var mesh = Mod156.Read(name, Archive.Extract(e), out var w); read[i] = (mesh, w.ToList(), null); }
            catch (InvalidDataException ex) { read[i] = (null, null, $"{e.Path}: {ex.Message}"); }
        });
        for (int i = 0; i < entries.Count; i++)
        {
            string name = entries[i].Path[(entries[i].Path.LastIndexOf('\\') + 1)..];
            if (IsBackdropModel(name)) { ExcludedModels.Add($"{name} (sky name)"); continue; }
            var (mesh, w, error) = read[i];
            if (error is not null) { Warnings.Add(error); continue; }
            // Sky domes under other names (s200 "sora" = sky, "kumo" = cloud): every material's base map is a sky texture.
            if (mesh!.SubMeshes.Count > 0 && mesh.SubMeshes.All(sm => sm.BaseMap is { } bm && IsSkyTexture(bm)))
            { ExcludedModels.Add($"{name} (sky texture)"); continue; }
            meshes.Add(mesh);
            Warnings.AddRange(w!);
            progress?.Report(name);
        }
        // Backdrops not caught by name (e.g. s402/s406 domes): a model whose box is far larger than the
        // region all placements occupy, in every horizontal direction. Inferred rule; see STAGE_MAPPING.md.
        if (Entities.Count > 0)
        {
            var lo = new Vector3(float.MaxValue); var hi = new Vector3(float.MinValue);
            foreach (var en in Entities.Where(x => !x.IsAdded)) { lo = Vector3.Min(lo, en.Position); hi = Vector3.Max(hi, en.Position); }
            float span = MathF.Max(hi.X - lo.X, hi.Z - lo.Z) + 2000f;
            foreach (var m in meshes.ToList())
            {
                var sz = m.BoundsMax - m.BoundsMin;
                if (sz.X > span * 8 && sz.Z > span * 8 && m.BoundsMin.X < lo.X && m.BoundsMax.X > hi.X && m.BoundsMin.Z < lo.Z && m.BoundsMax.Z > hi.Z)
                {
                    meshes.Remove(m);
                    ExcludedModels.Add($"{m.Name} (encloses stage, {sz.X:0}x{sz.Z:0})");
                }
            }
        }
        return meshes;
    }
}
