using System.Buffers.Binary;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Core.Stage;

/// <summary>
/// A kill-count condition in an AI FSM: a transition whose condition compares the property "EnemyKillNum" with a
/// constant (mConstS32), e.g. BossEmSet init → Boss1 when kills ≥ 20. Found in every Mercenaries BossEmSet (and s403
/// TorchEmSet); 37 on the 8 merce maps. The comparison operator is mCondition 8 on all of them ("at least";
/// confirmed in game, M8). Later bosses also wait for the previous one to die (FreeFlag set by
/// EnemyCheck), which is kept as it is. Id = "{fsm entry path}#kill{n}" (n = order in the file), stable across sessions.
/// </summary>
public sealed class KillTrigger
{
    public required string Id { get; init; }
    public required string Variant { get; init; }
    public required LayoutResource Fsm { get; init; }
    public required string FsmName { get; init; }
    public required string FromState { get; init; }
    public required string ToState { get; init; }
    /// <summary>The object holding mConstS32.</summary>
    public required XfsObject Constant { get; init; }
    public required byte[] OriginalBytes { get; init; }
    /// <summary>Spawn references the destination state sets (EnemySet actions), i.e. who appears.</summary>
    public required IReadOnlyList<SpawnReference> Spawns { get; init; }

    public int Kills => BinaryPrimitives.ReadInt32LittleEndian((byte[])Constant.Require("mConstS32").Values[0]!);
    public int OriginalKills => BinaryPrimitives.ReadInt32LittleEndian(OriginalBytes);
    public bool IsModified => Kills != OriginalKills;
    public string Label => $"{FsmName}: {ToState} after {Kills} kills";

    internal void Set(int v)
    {
        var f = Constant.Require("mConstS32");
        var b = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(b, v);
        f.Values.Clear(); f.Values.Add(b);
    }

    internal static IEnumerable<KillTrigger> Read(LayoutResource fsm, string variant, IReadOnlyList<SpawnReference> refs)
    {
        var root = fsm.Document.Root;
        string fsmName = root.GetString("mFSMName") ?? fsm.Entry.Path[(fsm.Entry.Path.LastIndexOf('\\') + 1)..];
        var states = root.Children("mStateList").ToList();
        int n = 0;
        foreach (var st in states)
        {
            string from = st.GetString("mStateName") ?? "";
            foreach (var tr in st.Children("mTransitionList"))
            {
                string to = tr.GetString("mDestinationStateName") ?? "";
                foreach (var cond in tr.Descendants().Where(o => o.Field("mParameterList") is not null))
                {
                    var ps = cond.Children("mParameterList").ToList();
                    if (!ps.Any(p => p.GetString("mPropertyName") == "EnemyKillNum")) continue;
                    var c = ps.FirstOrDefault(p => p.Field("mConstS32") is { Values: [byte[] { Length: 4 }] });
                    if (c is null) continue;
                    var dest = states.FirstOrDefault(s => s.GetString("mStateName") == to);
                    var setParams = dest?.Children("mActionList").Where(a => a.GetString("mActionName") == "EnemySet")
                                        .Select(a => a.GetString("mParamName")).ToHashSet() ?? [];
                    yield return new KillTrigger
                    {
                        Id = $"{fsm.Entry.Path}#kill{n++}", Variant = variant, Fsm = fsm, FsmName = fsmName,
                        FromState = from, ToState = to, Constant = c,
                        OriginalBytes = ((byte[])c.Require("mConstS32").Values[0]!).ToArray(),
                        Spawns = refs.Where(r => r.Fsm == fsm && setParams.Contains(r.ParamName)).ToList(),
                    };
                }
            }
        }
    }
}

public sealed class SetKillThresholdCommand : IEditCommand
{
    private readonly KillTrigger _t;
    private readonly int _before, _after;

    public SetKillThresholdCommand(KillTrigger t, int kills)
    {
        if (kills is < 0 or > 9999) throw new ArgumentException("Kills must be between 0 and 9999.");
        _t = t; _before = t.Kills; _after = kills;
        Description = $"{t.FsmName}: {t.ToState} after {kills} kills (was {_before})";
    }

    public string Description { get; }
    public void Do() => _t.Set(_after);
    public void Undo() => _t.Set(_before);
}
