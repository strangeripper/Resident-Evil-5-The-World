using RE5Editor.Core.Editing;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Core.Stage;

/// <summary>Meaning of one spawn-group setting and how sure we are.</summary>
public sealed record SpawnGroupSetting(string Field, string Label, string Help);

/// <summary>
/// An enemy-add group: an rAIFSM parameter object (class 6532636C on Mercenaries maps) that carries mKeepEmNum,
/// mAddEmNum, mMinEmNum, mWaitTimer … and a stock list of spawn records. Verified locally: 242 such objects on
/// s400–s407 all share one field layout. Id = "{fsm entry path}#{mParamName}", stable across sessions.
/// </summary>
public sealed class SpawnGroup
{
    public required string Id { get; init; }
    public required string Variant { get; init; }
    public required string FsmName { get; init; }
    public required string ParamName { get; init; }
    public required LayoutResource Fsm { get; init; }
    public required XfsObject Node { get; init; }
    public required IReadOnlyDictionary<string, byte[]> OriginalValues { get; init; }

    /// <summary>Spawn records in this group's stock list (enemies it can send).</summary>
    public List<SpawnReference> Stock { get; } = [];

    public string DisplayName => $"{FsmName} · {ParamName}";

    public IEnumerable<string> ChangedFields => OriginalValues
        .Where(kv => Node.Field(kv.Key)?.Values is not [byte[] b] || !b.AsSpan().SequenceEqual(kv.Value)).Select(kv => kv.Key);

    public bool IsModified => ChangedFields.Any();

    public string? Get(string field) =>
        Node.Field(field) is { Values: [byte[] b] } f ? FieldCatalog.Format(f.Def.Type, b) : null;

    /// <summary>
    /// Editable settings, most useful first. Labels are inferred from the field names and the values the game uses
    /// (mKeepEmNum is 30–40 in merceex, which has 400 enemies, versus 9–12 in merce). mKeepEmNum is confirmed in game (M5); the rest are not.
    /// </summary>
    public static readonly IReadOnlyList<SpawnGroupSetting> Settings =
    [
        new("mKeepEmNum", "Max enemies at once", "Enemies this group keeps alive on the map (merce 9–12, merceex 30–40, vss 3–6). Confirmed in game (M5, 2026-12-09): 12 → 30 on s400 brought far more majini at once."),
        new("mAddEmNum", "Enemies per wave", "Inferred: enemies added each time the group spawns (2 everywhere). Not yet confirmed in game."),
        new("mMinEmNum", "Refill below", "Inferred: the group spawns more when fewer than this are alive (3 everywhere). Not yet confirmed in game."),
        new("mWaitTimer", "Seconds between waves", "Inferred: delay between spawns (0.5, 1 or 4 in the game). Not yet confirmed in game."),
        new("mWaitRandom", "Random extra wait", "Inferred: random addition to the delay (0 everywhere). Not yet confirmed in game."),
        new("mIsRandom", "Random order", "Inferred: picks stock enemies in random order (true everywhere). Not yet confirmed in game."),
    ];

    public static SpawnGroupSetting? Describe(string field) => Settings.FirstOrDefault(s => s.Field == field);
}

/// <summary>Sets one setting on one or more spawn groups (undoable).</summary>
public sealed class SetGroupFieldCommand : IEditCommand
{
    private readonly SpawnGroup[] _groups;
    private readonly string _field;
    private readonly byte[][] _before;
    private readonly byte[] _after;

    public SetGroupFieldCommand(IReadOnlyList<SpawnGroup> groups, string field, string value)
    {
        if (groups.Count == 0) throw new ArgumentException("No spawn group selected.");
        if (SpawnGroup.Describe(field) is not { } setting) throw new ArgumentException($"{field} cannot be edited here.");
        var defs = groups.Select(g => g.Node.Field(field)?.Def).ToList();
        if (defs.Any(d => d is null) || defs.Any(d => d!.Type != defs[0]!.Type)) throw new ArgumentException($"Not every group has {field}.");
        var type = defs[0]!.Type;
        _after = FieldCatalog.Parse(type, value, out var err) ?? throw new ArgumentException(err);
        if (type is XfsType.F32 && BitConverter.ToSingle(_after) is < 0 or > 3600) throw new ArgumentException($"{setting.Label} must be between 0 and 3600 seconds.");
        if (field is "mKeepEmNum" or "mAddEmNum" or "mMinEmNum" && long.Parse(FieldCatalog.Format(type, _after)) is < 0 or > 100)
            throw new ArgumentException($"{setting.Label} must be between 0 and 100.");
        _groups = groups.ToArray(); _field = field;
        _before = _groups.Select(g => ((byte[])g.Node.Require(field).Values[0]!).ToArray()).ToArray();
        Description = groups.Count == 1 ? $"Set {setting.Label} of {groups[0].DisplayName} to {value.Trim()}"
                                        : $"Set {setting.Label} of {groups.Count} spawn groups to {value.Trim()}";
    }

    public string Description { get; }
    public void Do() { foreach (var g in _groups) Set(g, _after); }
    public void Undo() { for (int i = 0; i < _groups.Length; i++) Set(_groups[i], _before[i]); }
    private void Set(SpawnGroup g, byte[] v) { var f = g.Node.Require(_field); f.Values.Clear(); f.Values.Add(v.ToArray()); }
}
