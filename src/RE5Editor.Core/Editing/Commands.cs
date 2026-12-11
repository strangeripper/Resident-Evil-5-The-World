using System.Numerics;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Editing;

/// <summary>A reversible edit. Commands are the single way the UI (and future scripting/MCP) changes data.</summary>
public interface IEditCommand
{
    string Description { get; }
    void Do();
    void Undo();
}

public sealed record EntityTransform(Vector3 Position, Vector3 Angle);

/// <summary>Sets position and angle of one or more entities. One gizmo drag = one command.</summary>
public sealed class SetTransformCommand : IEditCommand
{
    private readonly PlacedEntity[] _entities;
    private readonly EntityTransform[] _before;
    private readonly EntityTransform[] _after;

    public SetTransformCommand(string description, IReadOnlyList<PlacedEntity> entities,
        IReadOnlyList<EntityTransform> before, IReadOnlyList<EntityTransform> after)
    {
        if (entities.Count != before.Count || entities.Count != after.Count)
            throw new ArgumentException("Entity and transform counts differ.");
        foreach (var t in after)
            if (!IsFinite(t.Position) || !IsFinite(t.Angle))
                throw new ArgumentException("Transform contains NaN or infinity.");
        Description = description;
        _entities = entities.ToArray(); _before = before.ToArray(); _after = after.ToArray();
    }

    public string Description { get; }
    public IReadOnlyList<PlacedEntity> Entities => _entities;

    public void Do() => Apply(_after);
    public void Undo() => Apply(_before);

    private void Apply(EntityTransform[] t)
    {
        for (int i = 0; i < _entities.Length; i++)
        {
            _entities[i].Position = t[i].Position;
            _entities[i].Angle = t[i].Angle;
        }
    }

    public static EntityTransform Capture(PlacedEntity e) => new(e.Position, e.Angle);

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}

/// <summary>
/// Duplicates enemies, items and placed objects (record appended to the same layout; for enemies the spawn records
/// are copied too). Undo removes the copies.
/// </summary>
public sealed class DuplicateEntitiesCommand : IEditCommand
{
    private readonly StageDocument _stage;
    private readonly PlacedEntity[] _sources;
    private readonly Vector3 _offset;
    private readonly SpawnReference? _into;
    private List<PlacedEntity>? _created;
    private readonly List<List<(SpawnReference, int)>> _removed = [];

    /// <param name="into">When set, the copies are listed only in this spawn table (see <see cref="StageDocument.DuplicateInto"/>).</param>
    public DuplicateEntitiesCommand(StageDocument stage, IReadOnlyList<PlacedEntity> sources, Vector3 offset, SpawnReference? into = null)
    {
        _into = into;
        if (sources.Count == 0 || !sources.All(StageDocument.CanDuplicate))
            throw new ArgumentException("Select enemies, items or objects (not ladders or other special objects) to duplicate.");
        _stage = stage; _sources = sources.ToArray(); _offset = offset;
        Description = sources.Count == 1 ? $"Duplicate {sources[0].DisplayName}" : $"Duplicate {sources.Count} placements";
    }

    public string Description { get; }
    public IReadOnlyList<PlacedEntity> Created => _created ?? [];

    public void Do()
    {
        if (_created is null)
        {
            _created = [];
            foreach (var s in _sources)
            {
                var e = _into is null ? _stage.DuplicateEntity(s) : _stage.DuplicateInto(s, _into);
                e.Position = s.Position + _offset;
                _created.Add(e);
            }
            return;
        }
        for (int i = 0; i < _created.Count; i++) _stage.RestoreAdded(_created[i], _removed[_created.Count - 1 - i]);
        _removed.Clear();
    }

    public void Undo()
    {
        _removed.Clear();
        for (int i = _created!.Count - 1; i >= 0; i--) _removed.Add(_stage.RemoveAdded(_created[i]));
    }
}

/// <summary>Removes enemies from every spawn table that references them (records are kept so indices never shift).</summary>
public sealed class DisableSpawnsCommand : IEditCommand
{
    private readonly StageDocument _stage;
    private readonly PlacedEntity[] _entities;
    private readonly List<List<(SpawnReference, int)>> _removed = [];

    public DisableSpawnsCommand(StageDocument stage, IReadOnlyList<PlacedEntity> entities)
    {
        var withRefs = entities.Where(e => e.Kind == EntityKind.Enemy && e.SpawnRefs.Count > 0).ToArray();
        if (withRefs.Length == 0) throw new ArgumentException("None of the selected enemies is referenced by a spawn table.");
        _stage = stage; _entities = withRefs;
        Description = withRefs.Length == 1 ? $"Remove {withRefs[0].DisplayName} from spawns" : $"Remove {withRefs.Length} enemies from spawns";
    }

    public string Description { get; }

    public void Do()
    {
        _removed.Clear();
        foreach (var e in _entities) _removed.Add(_stage.DisableSpawns(e));
    }

    public void Undo()
    {
        for (int i = _entities.Length - 1; i >= 0; i--) _stage.EnableSpawns(_entities[i], _removed[i]);
    }
}

/// <summary>Changes the unit class (enemy or item type). See <see cref="StageDocument.SetUnitClass"/>.</summary>
public sealed class SetUnitClassCommand : IEditCommand
{
    private readonly StageDocument _stage;
    private readonly PlacedEntity[] _entities;
    private readonly string[] _before;
    private readonly List<RE5Editor.Core.Xfs.XfsField>[] _snapshots;
    private readonly string _after;

    public SetUnitClassCommand(StageDocument stage, IReadOnlyList<PlacedEntity> entities, string unitClass)
    {
        if (entities.Count == 0) throw new ArgumentException("Nothing selected.");
        foreach (var e in entities)
            if (!stage.ReplacementCandidates(e).Contains(unitClass) && !(e.Kind == EntityKind.Enemy && stage.CanSetUnitClass(e, unitClass)))
                throw new ArgumentException($"{unitClass} is not a valid replacement for {e.DisplayName} (needs the same kind of record, {e.InfoClass}, on this map or another).");
        _stage = stage; _entities = entities.ToArray(); _after = unitClass;
        _before = _entities.Select(e => e.UnitClass).ToArray();
        _snapshots = _entities.Select(StageDocument.SnapshotInfo).ToArray();
        Description = entities.Count == 1 ? $"Change {entities[0].DisplayName} to {unitClass}" : $"Change {entities.Count} entities to {unitClass}";
    }

    public string Description { get; }

    public void Do() { foreach (var e in _entities) _stage.SetUnitClass(e, _after); }

    public void Undo()
    {
        for (int i = 0; i < _entities.Length; i++) StageDocument.RestoreInfo(_entities[i], _before[i], _snapshots[i]);
    }
}

public sealed class CommandStack
{
    private readonly Stack<IEditCommand> _undo = new();
    private readonly Stack<IEditCommand> _redo = new();
    private int _savedDepth;

    public event Action? Changed;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public string? UndoText => _undo.TryPeek(out var c) ? c.Description : null;
    public string? RedoText => _redo.TryPeek(out var c) ? c.Description : null;
    public bool IsDirty => _undo.Count != _savedDepth || _savedMismatch;
    private bool _savedMismatch;
    public IEnumerable<IEditCommand> History => _undo.Reverse();

    public void Execute(IEditCommand cmd)
    {
        cmd.Do();
        _undo.Push(cmd);
        if (_redo.Count > 0 && _savedDepth >= _undo.Count) _savedMismatch = true;
        _redo.Clear();
        Changed?.Invoke();
    }

    public void Undo()
    {
        if (!_undo.TryPop(out var c)) return;
        c.Undo();
        _redo.Push(c);
        Changed?.Invoke();
    }

    public void Redo()
    {
        if (!_redo.TryPop(out var c)) return;
        c.Do();
        _undo.Push(c);
        Changed?.Invoke();
    }

    public void MarkSaved()
    {
        _savedDepth = _undo.Count;
        _savedMismatch = false;
        Changed?.Invoke();
    }

    public void Clear()
    {
        _undo.Clear(); _redo.Clear(); _savedDepth = 0; _savedMismatch = false;
        Changed?.Invoke();
    }
}

/// <summary>Changes the stage's lighting and fog (Lighting &amp; Fog panel).</summary>
public sealed class SetLightingCommand(RE5Editor.Core.Stage.StageLighting lighting, RE5Editor.Core.Stage.LightingSettings next) : IEditCommand
{
    private readonly RE5Editor.Core.Stage.LightingSettings _prev = lighting.Settings;
    public string Description => "Change lighting and fog";
    public void Do() => lighting.Apply(next);
    public void Undo() => lighting.Apply(_prev);
}
