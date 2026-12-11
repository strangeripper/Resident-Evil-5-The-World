using System.Globalization;
using System.Text;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Analysis;

/// <summary>
/// Plain-language summary of one variant's encounter: who is there at the start, what each spawn group holds and how
/// it refills, bosses and totals. Counts come straight from the data. The wave arithmetic at the end is an estimate
/// from the inferred group settings (only "max enemies at once" is verified in game) and is labelled as such.
/// </summary>
public static class EncounterSummary
{
    public static string Build(StageDocument stage, string variant, IReadOnlyList<TriggerArea>? areas = null)
    {
        var sb = new StringBuilder();
        var enemies = stage.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy).ToList();
        var start = enemies.Where(e => e.SpawnsAtStart).ToList();
        sb.AppendLine($"Encounter summary — {stage.StageId}, {variant}");
        sb.AppendLine();
        sb.AppendLine($"At the start: {start.Count} enemies ({Types(start)})");
        var groups = stage.SpawnGroups.Where(g => g.Variant == variant).ToList();
        int stockTotal = 0;
        foreach (var g in groups)
        {
            var stock = stage.StockEntities(g).ToList();
            stockTotal += stock.Count;
            int keep = Int(g, "mKeepEmNum"), add = Int(g, "mAddEmNum"), min = Int(g, "mMinEmNum");
            string wait = g.Get("mWaitTimer") is { } w && float.TryParse(w, NumberStyles.Float, CultureInfo.InvariantCulture, out var ws) ? $"{ws:0.##} s" : "?";
            sb.AppendLine();
            sb.AppendLine($"{g.DisplayName}{(g.IsModified ? "  (edited)" : "")}");
            sb.AppendLine($"  holds {stock.Count} enemies ({Types(stock)})");
            if (areas is not null)
            {
                var mine = areas.Where(a => a.Variant == variant && a.Fsms.Contains(g.FsmName, StringComparer.OrdinalIgnoreCase)).ToList();
                sb.AppendLine(mine.Count == 0 ? $"  activation area: none found for {g.FsmName}"
                    : $"  activation area: {string.Join("; ", mine.Select(Box))}");
            }
            sb.AppendLine($"  max at once {keep}; adds {add} per wave when fewer than {min} remain; waits {wait} between waves");
            if (add > 0 && stock.Count > 0)
                sb.AppendLine($"  estimate: about {(int)Math.Ceiling(stock.Count / (double)add)} waves to send everyone (inferred settings)");
        }
        var boss = stage.SpawnReferences.Where(r => r.FsmName.Equals("BossEmSet", StringComparison.OrdinalIgnoreCase)
                                                    && r.Fsm.Entry.Path.Contains($@"\{variant}\", StringComparison.OrdinalIgnoreCase)).ToList();
        var bossEnts = enemies.Where(e => e.SpawnRefs.Any(boss.Contains)).ToList();
        sb.AppendLine();
        sb.AppendLine($"Boss table (BossEmSet): {bossEnts.Count} enemies ({Types(bossEnts)})");
        int reachable = enemies.Count(e => e.SpawnRefs.Count > 0);
        sb.AppendLine($"Total: {enemies.Count} enemy placements, {reachable} referenced by a spawn table; {start.Count} at start + {stockTotal} in groups.");
        sb.AppendLine();
        sb.AppendLine("Counts come from the stage data. Wave numbers are estimates: only 'max enemies at once' is confirmed in game.");
        return sb.ToString();
    }

    private static string Box(TriggerArea a)
    {
        float x0 = a.Corners.Min(c => c.X), x1 = a.Corners.Max(c => c.X), z0 = a.Corners.Min(c => c.Z), z1 = a.Corners.Max(c => c.Z);
        return $"x {x0:0}..{x1:0}, z {z0:0}..{z1:0}, y {a.FloorY:0}..{a.FloorY + a.Height:0}";
    }

    private static int Int(SpawnGroup g, string f) => int.TryParse(g.Get(f), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;

    private static string Types(IEnumerable<PlacedEntity> list)
    {
        var parts = list.GroupBy(e => e.UnitClass).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()}× {g.Key}").ToList();
        return parts.Count == 0 ? "none" : string.Join(", ", parts);
    }
}
