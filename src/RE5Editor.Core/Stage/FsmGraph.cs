using System.Globalization;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Core.Stage;

/// <summary>
/// Read-only view of an rAIFSM state machine for the node graph: states (with actions), transitions and readable
/// condition text. Node positions come from mUIPos (the original tool's layout: u32 x, u32 y), with a level layout
/// from the initial state when every position is zero. Condition codes: 8 = "at least" (confirmed in game, M8);
/// 1/2 on FreeFlag = set/clear, 7 = "greater than", 16 = all sub-conditions (inferred from use).
/// </summary>
public sealed class FsmGraph
{
    public sealed record Action(string Name, string Param);
    public sealed record Transition(string From, string To, string Condition, KillTrigger? Kill);
    public sealed record State(string Name, IReadOnlyList<Action> Actions, int X, int Y, bool IsInitial);

    public required string Name { get; init; }
    public required string EntryPath { get; init; }
    public required IReadOnlyList<State> States { get; init; }
    public required IReadOnlyList<Transition> Transitions { get; init; }

    public static FsmGraph Build(LayoutResource fsm, IEnumerable<KillTrigger> kills)
    {
        var root = fsm.Document.Root;
        var raw = root.Children("mStateList").ToList();
        // The start state; when the field is missing or empty, the first state.
        string initial = root.GetString("mInitialStateName") is { Length: > 0 } init ? init : raw.FirstOrDefault()?.GetString("mStateName") ?? "";
        var killList = kills.Where(k => k.Fsm == fsm).ToList();
        var transitions = new List<Transition>();
        var states = new List<(string Name, List<Action> Actions, int X, int Y)>();
        foreach (var st in raw)
        {
            string name = st.GetString("mStateName") ?? "?";
            var actions = st.Children("mActionList").Select(a => new Action(a.GetString("mActionName") ?? "?", a.GetString("mParamName") ?? "")).ToList();
            var (x, y) = UiPos(st);
            states.Add((name, actions, x, y));
            foreach (var tr in st.Children("mTransitionList"))
            {
                string to = tr.GetString("mDestinationStateName") ?? "?";
                var conds = tr.Children("mConditionList").Select(Describe).ToList();
                var kill = killList.FirstOrDefault(k => k.FromState == name && k.ToState == to && tr.Descendants().Contains(k.Constant));
                transitions.Add(new Transition(name, to, conds.Count == 0 ? "always" : string.Join(" and ", conds), kill));
            }
        }
        if (states.All(s => s.X == 0 && s.Y == 0)) states = AutoLayout(states, transitions, initial);
        return new FsmGraph
        {
            Name = root.GetString("mFSMName") ?? fsm.Entry.Path, EntryPath = fsm.Entry.Path,
            States = states.Select(s => new State(s.Name, s.Actions, s.X, s.Y, s.Name == initial)).ToList(),
            Transitions = transitions,
        };
    }

    private static (int, int) UiPos(XfsObject st)
    {
        if (st.Field("mUIPos") is { Values: [byte[] { Length: >= 8 } b] })
            return (BitConverter.ToInt32(b, 0), BitConverter.ToInt32(b, 4));
        return (0, 0);
    }

    /// <summary>Readable text of one condition (recursive for code 16).</summary>
    public static string Describe(XfsObject cond)
    {
        long code = cond.GetInteger("mCondition") ?? -1;
        var ps = cond.Children("mParameterList").ToList();
        if (code == 16)
        {
            var subs = ps.SelectMany(p => p.Children("mpSubCondition")).Select(Describe).ToList();
            return subs.Count == 0 ? "(empty)" : "(" + string.Join(" and ", subs) + ")";
        }
        string? prop = ps.Select(p => p.GetString("mPropertyName")).FirstOrDefault(n => !string.IsNullOrEmpty(n));
        long? index = ps.Select(p => p.GetInteger("mIndex")).FirstOrDefault(v => v is not null);
        long? constant = ps.Select(p => p.GetInteger("mConstS32")).FirstOrDefault(v => v is not null);
        string subject = prop switch
        {
            "EnemyKillNum" => "kills",
            "FreeFlag" => $"flag {index?.ToString(CultureInfo.InvariantCulture) ?? "?"}",
            "mCntState" => "state counter",
            null => "?",
            _ => prop,
        };
        return code switch
        {
            1 when constant is null => $"{subject} set",
            2 when constant is null => $"{subject} clear",
            7 => $"{subject} > {constant}",
            8 => $"{subject} ≥ {constant}",
            _ => $"{subject} [condition {code}{(constant is null ? "" : $" {constant}")}]",
        };
    }

    private static List<(string Name, List<Action> Actions, int X, int Y)> AutoLayout(
        List<(string Name, List<Action> Actions, int X, int Y)> states, List<Transition> trs, string initial)
    {
        var level = new Dictionary<string, int>();
        var queue = new Queue<string>();
        string start = states.Any(s => s.Name == initial) ? initial : states.FirstOrDefault().Name ?? "";
        level[start] = 0; queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var s = queue.Dequeue();
            foreach (var t in trs.Where(t => t.From == s && !level.ContainsKey(t.To)))
            { level[t.To] = level[s] + 1; queue.Enqueue(t.To); }
        }
        int maxLevel = level.Count == 0 ? 0 : level.Values.Max();
        var perLevel = new Dictionary<int, int>();
        return states.Select(s =>
        {
            int l = level.TryGetValue(s.Name, out var v) ? v : ++maxLevel;
            int col = perLevel[l] = perLevel.GetValueOrDefault(l) + 1;
            return (s.Name, s.Actions, 160 * col, 8 + 128 * l);
        }).ToList();
    }
}
