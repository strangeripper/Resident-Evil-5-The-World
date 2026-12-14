using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Project;

public sealed class EntityOverride
{
    public required string Id { get; set; }
    /// <summary>Unit class at the time of saving; used to detect a mismatched source archive.</summary>
    public required string UnitClass { get; set; }
    public required float[] Position { get; set; }
    public required float[] Angle { get; set; }
    /// <summary>Replacement unit class, when changed (schema 2).</summary>
    public string? NewUnitClass { get; set; }
    /// <summary>Removed from all spawn tables (schema 2).</summary>
    public bool SpawnsDisabled { get; set; }
    /// <summary>Other changed scalar fields, e.g. mLife, as invariant text (schema 2). Applied after a type change.</summary>
    public Dictionary<string, string>? Fields { get; set; }
}

/// <summary>A record appended by the editor (schema 2). Replayed in order before overrides.</summary>
/// <summary>Moved / resized trigger area (schema 4): id "{area table entry path}#{index}".</summary>
public sealed class AreaOverride
{
    public required string Id { get; set; }
    public required float[] Center { get; set; }
    public required float[] Size { get; set; }
    public float FloorY { get; set; }
    public float Height { get; set; }
}

/// <summary>Player start (schema 5): index in the stage's CoreResource.arc start list.</summary>
public sealed class StartOverride
{
    public int Index { get; set; }
    public float[] Position { get; set; } = [0, 0, 0];
    public float Angle { get; set; }
}

/// <summary>Lighting and fog (schema 5, optional): see StageLighting.</summary>
public sealed class LightingOverride
{
    public float FogStart { get; set; }
    public float FogEnd { get; set; }
    public float[] FogColor { get; set; } = [0, 0, 0, 0];
    public float LightScale { get; set; } = 1;
    public float BloomScale { get; set; } = 1;
    public float AmbientScale { get; set; } = 1;
}

/// <summary>Kill-count threshold (schema 4): id "{fsm entry path}#kill{n}".</summary>
public sealed class KillOverride
{
    public required string Id { get; set; }
    public int Kills { get; set; }
}

public sealed class GroupOverride
{
    /// <summary>Spawn group id: "{fsm entry path}#{mParamName}".</summary>
    public required string Id { get; set; }
    public required Dictionary<string, string> Fields { get; set; }
}

public sealed class AddedEntity
{
    public required string NewId { get; set; }
    public required string SourceId { get; set; }
    /// <summary>Listed only in the start table (StartEmSet) of its game mode (Enemy Catalogue, Remix bosses at the start).</summary>
    public bool IntoStart { get; set; }
    /// <summary>Story map: the copy is listed only in the editor's own script (StageDocument.StorySlot).</summary>
    public bool IntoStory { get; set; }
    /// <summary>Story map: the editor script (axis_setNN) the copy is in, so copies sharing a trigger box share it again.</summary>
    public string? StoryScript { get; set; }
    /// <summary>Takes over every spawn record of this record (boss replaced by a type of another record kind, "Enemies from another map").</summary>
    public string? ReplacesId { get; set; }
    /// <summary>A record of a kind the map did not have: type and set-info class, type data from another stage.</summary>
    public string? ImportUnit { get; set; }
    public string? ImportInfoClass { get; set; }
}

public sealed class HistoryEntry
{
    public DateTime UtcTime { get; set; }
    public string Action { get; set; } = "";
}

/// <summary>
/// Project file (.axis; older builds used .re5proj — same JSON, both open). Stores only differences from the original game data plus
/// fingerprints of the source archive, so original resources are never copied or modified.
/// </summary>
public sealed class EditorProject
{
    public const int CurrentSchemaVersion = 5;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string EditorVersion { get; set; } = "";
    public string StageId { get; set; } = "";
    public string SourceArchiveName { get; set; } = "";
    public string SourceArchiveSha256 { get; set; } = "";
    public long SourceArchiveLength { get; set; }
    public string GameExecutable { get; set; } = "";
    public long GameExecutableSize { get; set; }
    public string GameRoot { get; set; } = "";
    public List<AddedEntity> Added { get; set; } = [];
    public List<EntityOverride> Overrides { get; set; } = [];
    /// <summary>Spawn group settings (schema 3).</summary>
    public List<GroupOverride> Groups { get; set; } = [];
    /// <summary>Trigger area boxes (schema 4).</summary>
    public List<AreaOverride> Areas { get; set; } = [];
    /// <summary>Kill-count thresholds (schema 4).</summary>
    public List<KillOverride> Kills { get; set; } = [];
    /// <summary>Player starts (schema 5), stored in CoreResource.arc rather than the stage archive.</summary>
    public List<StartOverride> Starts { get; set; } = [];
    public LightingOverride? Lighting { get; set; }
    public List<HistoryEntry> History { get; set; } = [];

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static EditorProject Load(string path)
    {
        var p = JsonSerializer.Deserialize<EditorProject>(File.ReadAllText(path), Json)
                ?? throw new InvalidDataException("Project file is empty.");
        return Migrate(p);
    }

    /// <summary>Upgrades older schema versions in place. 1 -> 2 only adds optional fields (Added, NewUnitClass, SpawnsDisabled).</summary>
    public static EditorProject Migrate(EditorProject p)
    {
        if (p.SchemaVersion > CurrentSchemaVersion)
            throw new InvalidDataException($"Project schema {p.SchemaVersion} is newer than this editor supports ({CurrentSchemaVersion}).");
        p.SchemaVersion = CurrentSchemaVersion;
        return p;
    }

    public void Save(string path)
    {
        string json = JsonSerializer.Serialize(this, Json);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Captures every modified entity of the stage.</summary>
    public void CaptureFrom(StageDocument stage)
    {
        var infoOf = stage.Entities.ToDictionary(e => e.Id, e => e.InfoClass);
        if (stage.StoryDonor is { } donor) infoOf[donor.Id] = donor.InfoClass;
        Added = stage.Entities.Where(e => e.IsAdded)
            .Select(e =>
            {
                bool imported = infoOf.TryGetValue(e.DuplicatedFrom!, out var si) && si != e.InfoClass;
                return new AddedEntity
                {
                    NewId = e.Id, SourceId = e.DuplicatedFrom!, IntoStart = e.TookSpawnsFrom is null && e.SpawnRefs is [{ IsStart: true }],
                    IntoStory = e.TookSpawnsFrom is null && e.SpawnRefs is [{ } sr] && stage.IsStoryScript(sr.Fsm),
                    StoryScript = stage.StoryScriptOf(e),
                    ReplacesId = e.TookSpawnsFrom, ImportUnit = imported ? e.OriginalUnitClass : null, ImportInfoClass = imported ? e.InfoClass : null,
                };
            }).ToList();
        Overrides = stage.Entities.Where(e => e.IsModified).Select(e => new EntityOverride
        {
            Id = e.Id, UnitClass = e.OriginalUnitClass,
            Position = [e.Position.X, e.Position.Y, e.Position.Z],
            Angle = [e.Angle.X, e.Angle.Y, e.Angle.Z],
            NewUnitClass = e.UnitClass != e.OriginalUnitClass ? e.UnitClass : null,
            SpawnsDisabled = e.IsSpawnDisabled || (e.Kind == EntityKind.Enemy && e.IsAdded && !e.SpawnRefs.Any()),
            Fields = CaptureFields(e),
        }).ToList();
        Groups = stage.SpawnGroups.Where(g => g.IsModified).Select(g => new GroupOverride
        {
            Id = g.Id, Fields = g.ChangedFields.ToDictionary(f => f, f => g.Get(f)!),
        }).ToList();
        Kills = stage.KillTriggers.Where(k => k.IsModified).Select(k => new KillOverride { Id = k.Id, Kills = k.Kills }).ToList();
        Starts = stage.PlayerStarts?.Starts.Where(s => s.IsModified)
                     .Select(s => new StartOverride { Index = s.Index, Position = [s.Position.X, s.Position.Y, s.Position.Z], Angle = s.Angle }).ToList() ?? [];
        Lighting = stage.Lighting is { IsModified: true, Settings: var ls } ? new LightingOverride
        {
            FogStart = ls.FogStart, FogEnd = ls.FogEnd, FogColor = [ls.FogColor.X, ls.FogColor.Y, ls.FogColor.Z, ls.FogColor.W],
            LightScale = ls.LightScale, BloomScale = ls.BloomScale, AmbientScale = ls.AmbientScale,
        } : null;
        // A story trigger box is saved only while it still starts an added enemy.
        Areas = stage.TriggerAreas.Where(a => a.IsModified && (!stage.IsStoryTrigger(a) || stage.StoryTriggers.Contains(a))).Select(a => new AreaOverride
        {
            Id = a.Id, Center = [a.Center.X, a.Center.Y], Size = [a.Size.X, a.Size.Y], FloorY = a.FloorY, Height = a.Height,
        }).ToList();
    }

    private static Dictionary<string, string>? CaptureFields(PlacedEntity e)
    {
        var names = e.IsAdded
            ? e.Info.Fields.Where(f => f.Values is [byte[]] && FieldCatalog.IsEditableGenerically(f.Def)).Select(f => f.Def.Name)
            : e.ChangedFields.Where(n => n is not ("mPosition" or "mAngle"));
        var d = names.Select(n => e.Info.Require(n))
                     .Where(f => FieldCatalog.IsEditableGenerically(f.Def))
                     .ToDictionary(f => f.Def.Name, f => FieldCatalog.Format(f.Def.Type, (byte[])f.Values[0]!));
        return d.Count == 0 ? null : d;
    }

    /// <summary>Applies the project to a freshly opened stage. Returns problems (missing ids, class mismatch).</summary>
    public List<string> ApplyTo(StageDocument stage)
    {
        var problems = new List<string>();
        if (!string.Equals(stage.ArchiveSha256, SourceArchiveSha256, StringComparison.OrdinalIgnoreCase))
            problems.Add($"Source archive fingerprint differs from the project (project {SourceArchiveSha256[..Math.Min(12, SourceArchiveSha256.Length)]}…, installed {stage.ArchiveSha256[..12]}…).");
        foreach (var a in Added)
        {
            var src = stage.Entities.FirstOrDefault(e => e.Id == a.SourceId);
            if (src is null && a.IntoStory && stage.CanMakeStoryDonor && stage.EnsureStoryDonor() is { } sd && sd.Id == a.SourceId) src = sd;
            if (src is null && stage.StoryDonor?.Id == a.SourceId) src = stage.StoryDonor;
            if (src is null) { problems.Add($"Cannot duplicate {a.SourceId}: not found."); continue; }
            if (a.ReplacesId is not null)
            {
                var old = stage.Entities.FirstOrDefault(e => e.Id == a.ReplacesId);
                var id = src.SpawnRefs.FirstOrDefault();
                if (old is null || id is null) { problems.Add($"{a.NewId}: cannot replace {a.ReplacesId} (not found or not spawned)."); continue; }
                var copy = stage.AddUnlistedCopy(src);
                stage.TransferSpawns(old, copy, id.Type, id.No0);
                if (copy.Id != a.NewId) problems.Add($"Copy of {a.SourceId} became {copy.Id}, project expects {a.NewId}.");
                continue;
            }
            var start = a.IntoStory ? stage.StorySlot(Overrides.FirstOrDefault(o => o.Id == a.NewId) is { } ov ? new Vector3(ov.Position[0], ov.Position[1], ov.Position[2]) : src.Position, a.StoryScript) : a.IntoStart ? stage.Entities.Where(e => e.Variant == src.Variant).SelectMany(e => e.SpawnRefs).FirstOrDefault(r => r.IsStart) : null;
            if (a.IntoStart && start is null && a.ImportUnit is null) problems.Add($"{a.NewId}: no start table in {src.Variant}; copied with its source's spawn tables.");
            if (a.ImportUnit is { } iu && a.ImportInfoClass is { } ic)
            {
                if (stage.ExternalTemplate?.Invoke(iu, ic) is not { } foreign) { problems.Add($"{a.NewId}: {iu} type data not found; not added."); continue; }
                // Story maps have no start table: the copy keeps the donor's event tables (AddEnemyCommand, story maps).
                var imp = start is null ? stage.ImportWithTables(src, iu, ic, foreign) : stage.ImportInto(src, start, iu, ic, foreign);
                if (imp.Id != a.NewId) problems.Add($"{iu} became {imp.Id}, project expects {a.NewId}.");
                continue;
            }
            var created = start is null ? stage.DuplicateEntity(src) : stage.DuplicateInto(src, start);
            if (created.Id != a.NewId) problems.Add($"Duplicate of {a.SourceId} became {created.Id}, project expects {a.NewId}.");
        }
        var byId = stage.Entities.ToDictionary(e => e.Id);
        foreach (var o in Overrides)
        {
            if (!byId.TryGetValue(o.Id, out var e)) { problems.Add($"Entity {o.Id} not found in stage."); continue; }
            if (e.OriginalUnitClass != o.UnitClass) { problems.Add($"Entity {o.Id} is {e.OriginalUnitClass}, project expects {o.UnitClass}; skipped."); continue; }
            e.Position = new Vector3(o.Position[0], o.Position[1], o.Position[2]);
            e.Angle = new Vector3(o.Angle[0], o.Angle[1], o.Angle[2]);
            if (o.NewUnitClass is { } nu)
            {
                if (stage.ReplacementCandidates(e).Contains(nu) || (e.Kind == EntityKind.Enemy && stage.CanSetUnitClass(e, nu)))
                {
                    try { stage.SetUnitClass(e, nu); }
                    catch (InvalidOperationException ex) { problems.Add($"Entity {o.Id}: {ex.Message}"); }
                }
                else problems.Add($"Entity {o.Id}: {nu} is not a valid replacement here; kept {e.UnitClass}.");
            }
            foreach (var (name, value) in o.Fields ?? [])
            {
                try { new SetFieldCommand([e], name, value).Do(); }
                catch (ArgumentException ex) { problems.Add($"Entity {o.Id}: {ex.Message}"); }
            }
            if (o.SpawnsDisabled) stage.DisableSpawns(e);
        }
        foreach (var go in Groups ?? [])
        {
            var g = stage.SpawnGroups.FirstOrDefault(x => x.Id == go.Id);
            if (g is null) { problems.Add($"Spawn group {go.Id} not found in stage."); continue; }
            foreach (var (name, value) in go.Fields)
            {
                try { new SetGroupFieldCommand([g], name, value).Do(); }
                catch (ArgumentException ex) { problems.Add($"Spawn group {go.Id}: {ex.Message}"); }
            }
        }
        foreach (var so in Starts ?? [])
        {
            if (stage.PlayerStarts is not { } ps) { problems.Add($"Player start {so.Index + 1}: {PlayerStartSet.ArchiveName} not found next to the stage archive."); continue; }
            if (so.Index < 0 || so.Index >= ps.Starts.Count || so.Position is not { Length: 3 }) { problems.Add($"Player start {so.Index + 1} not found."); continue; }
            try { new SetPlayerStartCommand(ps.Starts[so.Index], new System.Numerics.Vector3(so.Position[0], so.Position[1], so.Position[2]), so.Angle).Do(); }
            catch (ArgumentException ex) { problems.Add($"Player start {so.Index + 1}: {ex.Message}"); }
        }
        foreach (var ko in Kills ?? [])
        {
            var k = stage.KillTriggers.FirstOrDefault(x => x.Id == ko.Id);
            if (k is null) { problems.Add($"Kill trigger {ko.Id} not found in stage."); continue; }
            try { new SetKillThresholdCommand(k, ko.Kills).Do(); }
            catch (ArgumentException ex) { problems.Add($"Kill trigger {ko.Id}: {ex.Message}"); }
        }
        if (Lighting is { } lo)
        {
            if (stage.Lighting is null) problems.Add("Lighting: this stage has no lighting files.");
            else try
            {
                var c = lo.FogColor is { Length: 4 } fc ? new Vector4(fc[0], fc[1], fc[2], fc[3]) : stage.Lighting.Original.FogColor;
                new SetLightingCommand(stage.Lighting, new LightingSettings(lo.FogStart, lo.FogEnd, c, lo.LightScale, lo.BloomScale, lo.AmbientScale)).Do();
            }
            catch (ArgumentException ex) { problems.Add($"Lighting: {ex.Message}"); }
        }
        foreach (var ao in Areas ?? [])
        {
            var a = stage.TriggerAreas.FirstOrDefault(x => x.Id == ao.Id);
            if (a is null) { problems.Add($"Trigger area {ao.Id} not found in stage."); continue; }
            try { new SetAreaBoxCommand(a, new Vector2(ao.Center[0], ao.Center[1]), new Vector2(ao.Size[0], ao.Size[1]), ao.FloorY, ao.Height).Do(); }
            catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException) { problems.Add($"Trigger area {ao.Id}: {ex.Message}"); }
        }
        return problems;
    }
}
