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
            doc.KillTriggers.AddRange(KillTrigger.Read(fsm, slash > 0 ? rel[..slash] : "(root)", doc.SpawnReferences));
        }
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

    private void AddEntities(LayoutResource res, string stageId)
    {
        var setInfos = res.Document.Root.Field("mSetInfos");
        if (setInfos is null) return;
        for (int i = 0; i < setInfos.Values.Count; i++)
            if (setInfos.Values[i] is XfsObject rec && CreateEntity(res, rec, i, null) is { } ent)
                Entities.Add(ent);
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

    /// <summary>Enemies in a spawn group's stock list (disabled ones are excluded).</summary>
    public IEnumerable<PlacedEntity> StockEntities(SpawnGroup g) => Entities.Where(e => e.SpawnRefs.Any(r => g.Stock.Contains(r)));

    private void ReadSpawnGroups(LayoutResource fsm, string stageId)
    {
        string rel = fsm.Entry.Path[$@"stage\{stageId}\soft\".Length..];
        int slash = rel.IndexOf('\\');
        string variant = slash > 0 ? rel[..slash] : "(root)";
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
        string path = r.Fsm.Entry.Path;
        string dir = path[..path.LastIndexOf('\\')];
        if (dir.EndsWith(@"\fix", StringComparison.OrdinalIgnoreCase)) dir = dir[..^4];
        if (dir.EndsWith(@"\fsm", StringComparison.OrdinalIgnoreCase)) dir = dir[..^4];
        return $@"{dir}\{StageId}_em{r.No0:00}";
    }

    private PlacedEntity? Link(SpawnReference r, bool warn)
    {
        string target = TargetEntry(r);
        var ent = Entities.FirstOrDefault(x => x.SourceEntry.Equals(target, StringComparison.OrdinalIgnoreCase) && x.RecordIndex == r.No1);
        if (ent is null) { if (warn) Warnings.Add($"{r.Fsm.Entry.Path} {r.ParamName}: no record em{r.No0:00} #{r.No1}"); return null; }
        ent.SpawnRefs.Add(r);
        return ent;
    }

    // ---- Structural edits (called by commands in RE5Editor.Core.Editing) ----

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
        DuplicateInto(donor, into, clone =>
        {
            var doc = donor.Resource.Document;
            int ci = doc.AddClass(foreignInfo.Class);
            var info = new XfsObject(ci, foreignInfo.Class, foreignInfo.Fields.Select(f => f.Clone()).ToList());
            if (info.Fields.Any(f => f.Values.Any(v => v is XfsObject)))
                throw new InvalidOperationException($"{unit} records hold nested objects; they cannot be copied between maps yet.");
            foreach (var f in info.Fields.Where(f => PlacementFields.Contains(f.Def.Name)))
                if (donor.Info.Field(f.Def.Name) is { } d && d.Def.Type == f.Def.Type && d.Values.Count == f.Values.Count)
                    for (int i = 0; i < f.Values.Count; i++) f.Values[i] = XfsField.CloneValue(d.Values[i]);
            clone.Require("mpInfo").Values[0] = info;
            clone.SetString("mInfoClass", infoClass);
            clone.SetString("mUnitClass", unit);
        });

    private PlacedEntity DuplicateInto(PlacedEntity source, SpawnReference into, Action<XfsObject>? transform)
    {
        if (!CanDuplicate(source)) throw new InvalidOperationException($"{source.DisplayName} ({source.InfoClass}) cannot be duplicated.");
        var template = source.SpawnRefs.FirstOrDefault() ?? throw new InvalidOperationException($"{source.DisplayName} is not in any spawn table.");
        var list = source.Resource.Document.Root.Require("mSetInfos").Values;
        var clone = source.Record.DeepClone();
        transform?.Invoke(clone);
        list.Add(clone);
        var ent = CreateEntity(source.Resource, clone, list.Count - 1, source.Id)
                  ?? throw new InvalidOperationException("Copied record has no position.");
        Entities.Add(ent);
        var node = into.Node.DeepClone();
        node.SetInteger("mType", template.Node.GetInteger("mType") ?? 0);
        node.SetInteger("mNo0", template.Node.GetInteger("mNo0") ?? 0);
        node.SetInteger("mNo1", ent.RecordIndex);
        into.Container.Add(node);
        var nr = new SpawnReference { Fsm = into.Fsm, ParamName = into.ParamName, Node = node, Container = into.Container };
        SpawnReferences.Add(nr);
        ent.SpawnRefs.Add(nr);
        SyncStock(nr, true);
        return ent;
    }

    public PlacedEntity DuplicateEntity(PlacedEntity source)
    {
        if (!CanDuplicate(source)) throw new InvalidOperationException($"{source.DisplayName} ({source.InfoClass}) cannot be duplicated.");
        var list = source.Resource.Document.Root.Require("mSetInfos").Values;
        var clone = source.Record.DeepClone();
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

    public IEnumerable<LayoutResource> DirtyResources => Layouts.Concat(Fsms).Concat(AreaTables).Where(l => l.IsDirty);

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
