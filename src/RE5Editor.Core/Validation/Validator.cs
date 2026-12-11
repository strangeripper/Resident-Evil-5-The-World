using System.Numerics;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Validation;

public enum Severity { Error, Warning, Information, Unverified }

public sealed record Diagnostic(Severity Severity, string Code, string Message, string? EntityId);

/// <summary>
/// Pre-export checks. Each rule states its evidence; rules without evidence are reported as Unverified,
/// never as errors.
/// </summary>
public static class Validator
{
    public static List<Diagnostic> Run(StageDocument stage, (Vector3 Min, Vector3 Max)? geometryBounds, NavMeshQuery? nav = null)
    {
        var d = new List<Diagnostic>();
        if (nav is not null) CheckNavMesh(stage, nav, d);
        var ids = new HashSet<string>();
        foreach (var e in stage.Entities)
        {
            if (!ids.Add(e.Id))
                d.Add(new(Severity.Error, "E001", $"Duplicate entity identity {e.Id}.", e.Id));
            var p = e.Position; var a = e.Angle;
            if (!Finite(p) || !Finite(a))
                d.Add(new(Severity.Error, "E002", $"{e.DisplayName}: position or angle is NaN/infinite.", e.Id));
            if (!e.IsModified) continue;

            // Evidence: every original s400 placement lies within the union of stage model bounding boxes.
            if (geometryBounds is { } b && (p.X < b.Min.X || p.Y < b.Min.Y - 100 || p.Z < b.Min.Z ||
                                             p.X > b.Max.X || p.Y > b.Max.Y || p.Z > b.Max.Z))
                d.Add(new(Severity.Warning, "W001", $"{e.DisplayName}: moved outside the stage geometry bounds.", e.Id));

            // Evidence: no original record has mAngle x/z != 0 for enemies on s400 (checked in tests).
            if (e.Kind == EntityKind.Enemy && (MathF.Abs(a.X) > 1e-4f || MathF.Abs(a.Z) > 1e-4f))
                d.Add(new(Severity.Unverified, "U001", $"{e.DisplayName}: pitch/roll are non-zero; in-game effect unknown.", e.Id));

            if (e.IsAdded)
                d.Add(new(Severity.Information, "I002", e.Kind == EntityKind.Enemy
                    ? $"{e.DisplayName}: added (copy of {e.DuplicatedFrom}), {e.SpawnRefs.Count} spawn reference(s)."
                    : $"{e.DisplayName}: added (copy of {e.DuplicatedFrom}).", e.Id));
            else if (e.Position != e.OriginalPosition)
                d.Add(new(Severity.Information, "I001", $"{e.DisplayName}: moved {Vector3.Distance(e.OriginalPosition, p):F1} units.", e.Id));
            if (e.Kind == EntityKind.Enemy && e.IsAdded && e.SpawnRefs.Count == 0)
                d.Add(new(Severity.Warning, "W002", $"{e.DisplayName}: added but no spawn table references it, so it will most likely never appear.", e.Id));
            if (e.IsSpawnDisabled)
                d.Add(new(Severity.Unverified, "U002", $"{e.DisplayName}: removed from spawn tables; expected not to appear (not yet confirmed in game).", e.Id));
            if (e.UnitClass != e.OriginalUnitClass)
                d.Add(new(Severity.Unverified, "U003", $"{e.DisplayName}: type changed from {e.OriginalUnitClass}; same record layout and already used on this stage, gameplay not yet confirmed.", e.Id));
        }
        // Start-spawn totals per variant. Evidence: merce StartEmSet lists 12 records on s400 and EmSetArea
        // EnemyAdd uses mKeepEmNum = 12. Whether the engine caps simultaneous enemies is unknown.
        foreach (var g in stage.Entities.Where(e => e.Kind == EntityKind.Enemy).GroupBy(e => e.Variant))
        {
            int now = g.Count(e => e.SpawnsAtStart);
            int orig = g.Count(e => !e.IsAdded && e.SpawnRefs.Concat(e.DisabledReferences).Any(r => r.IsStart));
            if (now > orig)
                d.Add(new(Severity.Unverified, "U004", $"{g.Key}: {now} enemies spawn at start (originally {orig}); the engine's limit is not known.", null));
        }
        foreach (var g in stage.SpawnGroups.Where(g => g.IsModified))
        {
            long? keep = Num(g.Get("mKeepEmNum")), add = Num(g.Get("mAddEmNum")), min = Num(g.Get("mMinEmNum"));
            d.Add(new(Severity.Unverified, "U005", $"{g.Variant} {g.DisplayName}: spawn group settings changed ({string.Join(", ", g.ChangedFields)}); effect not yet confirmed in game.", null));
            if (keep == 0) d.Add(new(Severity.Warning, "W003", $"{g.Variant} {g.DisplayName}: max enemies at once is 0, so this group may never spawn.", null));
            if (add == 0) d.Add(new(Severity.Warning, "W003", $"{g.Variant} {g.DisplayName}: enemies per wave is 0, so this group may never spawn.", null));
            if (keep is { } k && min is { } m && m > k) d.Add(new(Severity.Warning, "W004", $"{g.Variant} {g.DisplayName}: refill threshold ({m}) is above max enemies at once ({k}).", null));
            if (keep is { } k2 && k2 > g.Stock.Count) d.Add(new(Severity.Information, "I003", $"{g.Variant} {g.DisplayName}: max enemies at once ({k2}) is more than the {g.Stock.Count} enemies in its stock list.", null));
        }
        foreach (var k in stage.KillTriggers.Where(k => k.IsModified))
            d.Add(new(Severity.Information, "U008", $"{k.Variant} {k.FsmName}: {k.ToState} now after {k.Kills} kills (was {k.OriginalKills}). Later bosses also wait for the previous one to die.", null));
        foreach (var grp in stage.KillTriggers.GroupBy(k => k.Fsm))
        {
            var list = grp.ToList();
            for (int i = 1; i < list.Count; i++)
                if (list[i].Kills < list[i - 1].Kills && (list[i].IsModified || list[i - 1].IsModified))
                    d.Add(new(Severity.Information, "I004", $"{list[i].Variant} {list[i].FsmName}: {list[i].ToState} ({list[i].Kills} kills) is set lower than {list[i - 1].ToState} ({list[i - 1].Kills}); it still waits for the earlier step.", null));
        }
        foreach (var a in stage.TriggerAreas.Where(a => a.IsModified))
        {
            d.Add(new(Severity.Unverified, "U007", $"{a.Variant} area {a.Label}: box moved or resized. Areas decide where spawn groups run (confirmed in game, M7); check the new box covers where players fight.", null));
            // W006: the area starts spawn groups whose stock it used to cover and now covers none of.
            foreach (var g in stage.SpawnGroups.Where(g => g.Variant == a.Variant && a.Fsms.Contains(g.FsmName, StringComparer.OrdinalIgnoreCase)))
            {
                var stock = stage.StockEntities(g).ToList();
                if (stock.Count > 0 && stock.Any(e => a.ContainsOriginal(e.IsAdded ? e.Position : e.OriginalPosition)) && !stock.Any(e => a.Contains(e.Position)))
                    d.Add(new(Severity.Warning, "W006", $"{a.Variant} {g.DisplayName}: none of its {stock.Count} enemies are inside its activation area any more.", null));
            }
        }
        if (stage.PlayerStarts?.Starts.Count(s => s.IsModified) is > 0 and var movedStarts)
            d.Add(new(Severity.Information, "I005", $"Player start moved ({movedStarts} of {stage.PlayerStarts.Starts.Count} start points). Starts are stored in {PlayerStartSet.ArchiveName}, which the build writes next to the map file and Install also replaces (with a backup).", null));
        foreach (var w in stage.Warnings)
            d.Add(new(Severity.Warning, "W100", w, null));
        d.Add(new(Severity.Unverified, "U100",
            "Verified in game so far on s400: moving enemies, duplicating enemies, changing enemy type, moving items, spawn group max enemies at once, and copied items, objects and time bonus seconds. Other edits still need an in-game test.", null));
        return d;
    }

    /// <summary>
    /// W005: an edited enemy stands off the navigation mesh although every original record of its type on this stage
    /// stands on it. Evidence (nav-audit, s400–s407 merce): 1,113 of 1,206 original enemies are on the navmesh within
    /// 150 units; the exceptions are whole types (uEm12 on s403, uEm32 on s404), which this rule skips.
    /// </summary>
    private static void CheckNavMesh(StageDocument stage, NavMeshQuery nav, List<Diagnostic> d)
    {
        var walkers = stage.Entities.Where(e => e.Kind == EntityKind.Enemy && !e.IsAdded)
            .GroupBy(e => (e.Variant, e.OriginalUnitClass))
            .Where(g => g.All(e => nav.IsOnMesh(e.OriginalPosition)))
            .Select(g => g.Key).ToHashSet();
        foreach (var e in stage.Entities.Where(e => e.Kind == EntityKind.Enemy && (e.IsAdded || e.Position != e.OriginalPosition)))
        {
            if (!walkers.Contains((e.Variant, e.UnitClass)) || nav.IsOnMesh(e.Position)) continue;
            d.Add(new(Severity.Warning, "W005", $"{e.DisplayName}: not on the walkable area (navigation mesh); "
                + "every original enemy of this type stands on it, so this one may get stuck or fall.", e.Id));
        }
        if (stage.PlayerStarts is { } ps && ps.Starts.All(s => nav.IsOnMesh(s.OriginalPosition)))
            foreach (var s in ps.Starts.Where(s => s.IsModified && !nav.IsOnMesh(s.Position)))
                d.Add(new(Severity.Warning, "W007", $"Player {s.Label}: not on the walkable area (navigation mesh); every original start is.", null));
    }

    private static long? Num(string? s) => long.TryParse(s, out var v) ? v : null;

    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
