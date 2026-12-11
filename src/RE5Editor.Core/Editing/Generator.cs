using System.Numerics;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Editing;

/// <summary>
/// Seeded encounter generator ("Remix"). Builds one undoable command from verified edits only: enemy type swaps
/// (same rules as <see cref="SetUnitClassCommand"/>, confirmed in game M2), moves that stay on the navmesh (M1),
/// and boss kill thresholds (M8). The same seed and options on the same archive always give the same result.
/// Bosses (placements a kill trigger brings in) keep their type and position unless <see cref="IncludeBosses"/>.
/// </summary>
public sealed class EncounterGenerator
{
    public int Seed { get; init; }
    public string Variant { get; init; } = "merce";
    /// <summary>Chance (0–1) that each ordinary enemy gets a different type.</summary>
    public double SwapChance { get; init; } = 0.5;
    /// <summary>How far (units) enemies may be moved; 0 = no moves. Moves land on the navmesh near the old height.</summary>
    public float MoveRadius { get; init; } = 0;
    /// <summary>Boss kill thresholds are scaled by a random factor in [1 - x, 1 + x]; 0 = unchanged.</summary>
    public double BossTimingSpread { get; init; } = 0;
    public bool IncludeBosses { get; init; }
    /// <summary>Copies of ordinary enemies to add, as a fraction (0–2) of their number. Copies spawn under the same conditions (M3).</summary>
    public double ExtraEnemies { get; init; } = 0;
    /// <summary>How many start enemies become a boss type, so bosses are out from the first second.</summary>
    public int BossesAtStart { get; init; } = 0;
    /// <summary>Multiplier for every spawn group's "max enemies at once" (M5), capped at 40 (the highest the game uses).</summary>
    public double MaxAtOnceFactor { get; init; } = 1;

    public sealed record Result(IEditCommand? Command, IReadOnlyList<string> Log);

    public Result Create(StageDocument stage, NavMeshQuery? nav)
    {
        var rng = new Random(Seed);
        var log = new List<string>();
        var parts = new List<IEditCommand>();
        var bosses = stage.KillTriggers.Where(k => k.Variant == Variant).SelectMany(stage.SpawnedBy).ToHashSet();
        var bossClasses = bosses.Select(b => b.OriginalUnitClass).ToHashSet();
        var enemies = stage.Entities.Where(e => e.Variant == Variant && e.Kind == EntityKind.Enemy && (IncludeBosses || !bosses.Contains(e)))
                                    .OrderBy(e => e.Id, StringComparer.Ordinal).ToList();

        // Bosses at the start: copies of this map's boss placements, listed in the start table (StartEmSet), placed
        // on the navmesh near random start enemies. Boss records use their own set-info class, so this copies them
        // rather than changing an ordinary enemy's type.
        var reserved = new HashSet<PlacedEntity>();
        if (BossesAtStart > 0)
        {
            var bossSources = bosses.Where(StageDocument.CanDuplicate).OrderBy(b => b.Id, StringComparer.Ordinal).ToList();
            var startRef = stage.Entities.Where(e => e.Variant == Variant).SelectMany(e => e.SpawnRefs).FirstOrDefault(r => r.IsStart);
            var starters = enemies.Where(e => e.SpawnsAtStart).ToList();
            if (bossSources.Count == 0) log.Add("Bosses at start skipped: this map has no boss placement.");
            else if (startRef is null || starters.Count == 0) log.Add("Bosses at start skipped: this map has no start spawn table.");
            else
            {
                int n = 0;
                for (int i = 0; i < BossesAtStart; i++)
                {
                    var src = bossSources[rng.Next(bossSources.Count)];
                    var near = starters[rng.Next(starters.Count)].Position;
                    var spot = nav is null ? near : NavSpot(nav, rng, near, 300);
                    if (spot is null) continue;
                    parts.Add(new DuplicateEntitiesCommand(stage, [src], spot.Value - src.Position, startRef));
                    n++;
                }
                log.Add($"{n} bosses added at the start ({string.Join(", ", bossSources.Select(b => b.UnitClass).Distinct())}).");
            }
        }

        // Extra enemies: copies of ordinary enemies placed near their source on the navmesh.
        if (ExtraEnemies > 0)
        {
            var sources = enemies.Where(e => !reserved.Contains(e) && StageDocument.CanDuplicate(e) && !e.IsSpawnDisabled).ToList();
            int want = (int)Math.Round(sources.Count * Math.Clamp(ExtraEnemies, 0, 2)), made = 0, start = 0;
            for (int i = 0; i < want && sources.Count > 0; i++)
            {
                var src = sources[rng.Next(sources.Count)];
                var spot = nav is null ? (Vector3?)new Vector3((float)(rng.NextDouble() * 200 - 100), 0, (float)(rng.NextDouble() * 200 - 100)) + src.Position
                                       : NavSpot(nav, rng, src.Position, 400);
                if (spot is null) continue;
                parts.Add(new DuplicateEntitiesCommand(stage, [src], spot.Value - src.Position));
                made++; if (src.SpawnsAtStart) start++;
            }
            log.Add($"{made} extra enemies added ({start} of them at the start of the match).");
        }

        // Max enemies at once.
        if (MaxAtOnceFactor > 1)
        {
            int changed = 0;
            foreach (var g in stage.SpawnGroups.Where(g => g.Variant == Variant))
                if (long.TryParse(g.Get("mKeepEmNum"), out var keep))
                {
                    long v = Math.Min(40, (long)Math.Round(keep * MaxAtOnceFactor));
                    if (v <= keep) continue;
                    parts.Add(new SetGroupFieldCommand([g], "mKeepEmNum", v.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    changed++;
                }
            log.Add($"Max enemies at once raised in {changed} spawn groups (×{MaxAtOnceFactor:0.##}, at most 40).");
        }

        // Types: draw from the classes already in this variant (and, without bosses, not a boss class).
        int swaps = 0;
        foreach (var group in enemies.GroupBy(e => e.UnitClass).OrderBy(g => g.Key, StringComparer.Ordinal))
            foreach (var e in group)
            {
                if (reserved.Contains(e) || rng.NextDouble() >= SwapChance) continue;
                var pool = stage.ReplacementCandidates(e).Where(c => c != e.UnitClass && (IncludeBosses || !bossClasses.Contains(c))).ToList();
                if (pool.Count == 0) continue;
                var cls = pool[rng.Next(pool.Count)];
                parts.Add(new SetUnitClassCommand(stage, [e], cls));
                swaps++;
            }
        if (swaps > 0) log.Add($"{swaps} enemies changed type.");

        // Moves: random point within the radius that is on the walkable mesh near the current height.
        if (MoveRadius > 0)
        {
            if (nav is null) log.Add("Moves skipped: this map has no navigation mesh.");
            else
            {
                var moved = new List<PlacedEntity>(); var after = new List<EntityTransform>();
                int failed = 0;
                foreach (var e in enemies)
                {
                    var target = NavSpot(nav, rng, e.Position, MoveRadius);
                    if (target is null) { failed++; continue; }
                    float yaw = (float)(rng.NextDouble() * Math.PI * 2 - Math.PI);
                    moved.Add(e); after.Add(new EntityTransform(target.Value, e.Angle with { Y = yaw }));
                }
                if (moved.Count > 0)
                    parts.Add(new SetTransformCommand("Remix positions", moved, moved.Select(SetTransformCommand.Capture).ToList(), after));
                log.Add($"{moved.Count} enemies moved (up to {MoveRadius:0} units, on the navmesh){(failed > 0 ? $"; {failed} kept in place (no walkable spot found)" : "")}.");
            }
        }

        // Boss timing: scale each state machine's thresholds, keeping them in increasing order.
        if (BossTimingSpread > 0)
            foreach (var fsm in stage.KillTriggers.Where(k => k.Variant == Variant).GroupBy(k => k.Fsm))
            {
                int prev = 0;
                foreach (var k in fsm)
                {
                    double f = 1 + (rng.NextDouble() * 2 - 1) * BossTimingSpread;
                    int v = Math.Clamp((int)Math.Round(k.Kills * f), prev + 1, 9999);
                    prev = v;
                    if (v == k.Kills) continue;
                    parts.Add(new SetKillThresholdCommand(k, v));
                    log.Add($"{k.FsmName}: {k.ToState} after {v} kills (was {k.Kills}).");
                }
            }

        if (parts.Count == 0) { log.Add("Nothing to change with these options."); return new Result(null, log); }
        return new Result(new CompositeCommand($"Remix encounter (seed {Seed})", parts), log);
    }

    /// <summary>Random point within <paramref name="radius"/> that is on the walkable mesh within 150 units of the old height.</summary>
    private static Vector3? NavSpot(NavMeshQuery nav, Random rng, Vector3 from, float radius)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            double ang = rng.NextDouble() * Math.PI * 2, r = radius * Math.Sqrt(rng.NextDouble());
            float x = from.X + (float)(Math.Cos(ang) * r), z = from.Z + (float)(Math.Sin(ang) * r);
            if (nav.SurfaceNear(x, z, from.Y) is { } y && MathF.Abs(y - from.Y) <= 150) return new Vector3(x, y, z);
        }
        return null;
    }
}
