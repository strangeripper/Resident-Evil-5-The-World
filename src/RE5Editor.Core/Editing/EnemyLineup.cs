using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Editing;

/// <summary>One enemy type in a map's lineup: how many records use it, and whether it is a boss (spawned by a kill trigger).</summary>
public sealed record LineupEntry(string Unit, string InfoClass, int Count, bool Boss);

/// <summary>
/// "Enemies from another map": gives every enemy of a game mode a type from another map's lineup, bosses from its bosses.
/// Built on the same type change as Change Type (type data from an original record, M3), with type data from other stages
/// (M14). A type can only go into a record of the same kind (set-info class); types that fit no record here are reported.
/// </summary>
public static class EnemyLineup
{
    /// <summary>The enemy types of a game mode, most common first.</summary>
    public static IReadOnlyList<LineupEntry> Of(StageDocument stage, string variant)
    {
        var bosses = Bosses(stage, variant);
        return stage.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy && !e.IsAdded)
                    .GroupBy(e => (e.OriginalUnitClass, e.InfoClass, Boss: bosses.Contains(e)))
                    .Select(g => new LineupEntry(g.Key.OriginalUnitClass, g.Key.InfoClass, g.Count(), g.Key.Boss))
                    .OrderBy(x => x.Boss).ThenByDescending(x => x.Count).ThenBy(x => x.Unit, StringComparer.Ordinal).ToList();
    }

    /// <summary>Records spawned by a kill trigger (the "after N kills" bosses).</summary>
    public static HashSet<PlacedEntity> Bosses(StageDocument stage, string variant) =>
        stage.KillTriggers.Where(k => k.Variant == variant).SelectMany(stage.SpawnedBy).ToHashSet();

    /// <param name="NotUsed">Source types no record here can take (their kind of record is not on this map).</param>
    public sealed record Result(IEditCommand? Command, IReadOnlyList<string> Log, IReadOnlyList<string> NotUsed);

    /// <summary>
    /// Ordinary enemies get a type drawn from the source's ordinary types (weighted by how often the source uses them),
    /// bosses get the source's boss types in turn. Enemies with no compatible type keep theirs. Deterministic for a seed.
    /// </summary>
    public static Result Apply(StageDocument stage, string variant, IReadOnlyList<LineupEntry> source, string sourceName, int seed = 1)
    {
        var rng = new Random(seed);
        var log = new List<string>();
        var bosses = Bosses(stage, variant);
        var targets = stage.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy)
                           .OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
        var chosen = new Dictionary<string, List<PlacedEntity>>(StringComparer.Ordinal);
        var bossTurn = new Dictionary<string, int>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        var swapped = new List<string>();
        var parts = new List<IEditCommand>();
        var killSpawns = stage.KillTriggers.Where(k => k.Variant == variant).SelectMany(k => k.Spawns).ToHashSet();
        int kept = 0;
        foreach (var e in targets)
        {
            bool boss = bosses.Contains(e);
            var pool = source.Where(s => s.Boss == boss && Fits(stage, e, s.Unit)).ToList();
            if (pool.Count == 0 && boss && e.SpawnRefs.FirstOrDefault(r => killSpawns.Contains(r)) is { } bossRef)
            {
                // The source's bosses use another kind of record: put a copy of a fitting record here into the boss's
                // spawn entry, give it the boss type, and take the original boss out of it.
                var srcBosses = source.Where(s => s.Boss).ToList();
                int turn = bossTurn.GetValueOrDefault("*");
                bossTurn["*"] = turn + 1;
                for (int k = 0; k < srcBosses.Count; k++)
                {
                    string u = srcBosses[(turn + k) % srcBosses.Count].Unit;
                    var donor = AddEnemyCommand.Sources(stage, variant, u).FirstOrDefault() ?? AddEnemyCommand.Donor(stage, variant, u);
                    if (donor is null || donor.SpawnRefs.Count == 0) continue;
                    parts.Add(new BossSwapCommand(stage, e, donor, bossRef, u));
                    used.Add(u); swapped.Add(u);
                    goto next;
                }
            }
            if (pool.Count == 0) { kept++; continue; }
            string unit;
            if (boss)
            {
                int turn = bossTurn.GetValueOrDefault(e.InfoClass);
                unit = pool[turn % pool.Count].Unit;
                bossTurn[e.InfoClass] = turn + 1;
            }
            else
            {
                int roll = rng.Next(pool.Sum(p => p.Count));
                unit = pool.First(p => (roll -= p.Count) < 0).Unit;
            }
            used.Add(unit);
            if (unit == e.UnitClass) continue;
            if (!chosen.TryGetValue(unit, out var list)) chosen[unit] = list = [];
            list.Add(e);
            next:;
        }
        // Boss copies first, so they are copies of unchanged records (a saved project makes them before type changes).
        parts.AddRange(chosen.OrderBy(c => c.Key, StringComparer.Ordinal)
                                   .Select(c => (IEditCommand)new SetUnitClassCommand(stage, c.Value, c.Key)));
        int changed = chosen.Values.Sum(v => v.Count);
        log.Add($"{changed} enemies now use {sourceName}'s enemies ({string.Join(", ", chosen.OrderByDescending(c => c.Value.Count).Select(c => $"{c.Value.Count} × {Analysis.EnemyCatalog.NameOf(c.Key) ?? c.Key}"))}).");
        if (swapped.Count > 0) log.Add($"{swapped.Count} bosses replaced by {sourceName}'s bosses ({string.Join(", ", swapped.GroupBy(x => x).Select(g => $"{g.Count()} × {Analysis.EnemyCatalog.NameOf(g.Key) ?? g.Key}"))}), made from a fitting enemy record here.");
        if (kept > 0) log.Add($"{kept} enemies kept their type: {sourceName} has no enemy that fits their kind of record.");
        var notUsed = source.Where(s => !used.Contains(s.Unit)).Select(s => s.Unit).Distinct().ToList();
        foreach (var s in notUsed)
            log.Add($"{Analysis.EnemyCatalog.NameOf(s) ?? s} ({s}) not used: no enemy here has its kind of record.");
        return new Result(parts.Count == 0 ? null : new CompositeCommand($"Enemies from {sourceName}", parts), log, notUsed);
    }

    private static bool Fits(StageDocument stage, PlacedEntity e, string unit) => stage.CanSetUnitClass(e, unit);
}

/// <summary>
/// Replaces a boss whose record kind does not fit the new boss type: a copy of <paramref name="donor"/> (a record of a kind the
/// new type uses, in no spawn table) at the boss's spot gets the new type, and every spawn record that named the boss (its
/// spawn, and the next boss's "previous boss dead" check) now names the copy. The old boss record stays, unreferenced.
/// </summary>
public sealed class BossSwapCommand(StageDocument stage, PlacedEntity boss, PlacedEntity donor, SpawnReference bossRef, string unit) : IEditCommand
{
    private PlacedEntity? _copy;
    private List<(SpawnReference Ref, long Type, long No0, long No1)>? _old;
    private readonly SpawnReference _bossRef = bossRef;

    public string Description { get; } = $"Replace boss {boss.DisplayName} with {unit}";
    public PlacedEntity? Created => _copy;

    public void Do()
    {
        var id = donor.SpawnRefs.FirstOrDefault() ?? throw new InvalidOperationException($"{donor.DisplayName} is in no spawn table.");
        if (_copy is null)
        {
            _copy = stage.AddUnlistedCopy(donor);
            _copy.Position = boss.Position;
            _copy.Angle = boss.Angle;
            if (_copy.UnitClass != unit) stage.SetUnitClass(_copy, unit);
        }
        else stage.RestoreAdded(_copy, []);
        _old = stage.TransferSpawns(boss, _copy, id.Type, id.No0);
    }

    public void Undo()
    {
        stage.UndoTransferSpawns(boss, _copy!, _old!);
        stage.RemoveAdded(_copy!);
    }
}
