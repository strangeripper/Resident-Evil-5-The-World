using System.Text;
using RE5Editor.Core.Arc;
using RE5Editor.Core.Integrity;
using RE5Editor.Core.Stage;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Core.Build;

public sealed record BuildResult(bool Success, string OutputArchive, string Report, IReadOnlyList<string> ModifiedEntries)
{
    /// <summary>Built CoreResource.arc when player starts were edited (also needs installing), else null.</summary>
    public string? CoreArchive { get; init; }
    /// <summary>Built sNNNSub.arc when Reunion ("mercedc") data was edited (also needs installing), else null.</summary>
    public string? SubArchive { get; init; }
}

/// <summary>
/// Builds a modified stage archive into a separate output folder, then reopens it and verifies:
/// every untouched entry is byte-identical (payload and compressed bytes), every modified entry decodes,
/// and every edited entity reads back with the intended transform.
/// </summary>
public static class ModBuilder
{
    public static BuildResult Build(StageDocument stage, string outputRoot, Func<string, bool> isInsideGame)
    {
        string outDir = Path.Combine(outputRoot, "nativePC_MT", "Image", "Archive");
        string outFile = Path.Combine(outDir, stage.StageId + ".arc");
        if (isInsideGame(outFile))
            throw new InvalidOperationException("Build output must not be inside the game directory.");

        var log = new StringBuilder();
        byte[] original = File.ReadAllBytes(stage.ArchivePath);
        if (ArcIntegrity.Sha256Hex(original) != stage.ArchiveSha256)
            return new BuildResult(false, outFile, "Source archive changed on disk since it was opened. Reopen the stage.", []);

        byte[] built = stage.BuildArchive(out var modified);
        log.AppendLine($"Modified entries: {modified.Count}");
        foreach (var m in modified) log.AppendLine($"  {m}");

        try
        {
            ArcWriter.WriteAtomic(outFile, built);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new BuildResult(false, outFile, $"Write failed: {ex.Message}", modified);
        }

        // Player starts: a second archive (CoreResource.arc) with only the stage's start entry replaced.
        string coreOut = Path.Combine(outDir, PlayerStartSet.ArchiveName);
        bool coreOk = true;
        string? coreBuilt = null;
        if (stage.PlayerStarts is { IsModified: true } ps)
        {
            byte[] coreOriginal = File.ReadAllBytes(ps.ArchivePath);
            if (ArcIntegrity.Sha256Hex(coreOriginal) != ps.ArchiveSha256)
                return new BuildResult(false, outFile, $"{PlayerStartSet.ArchiveName} changed on disk since it was opened. Reopen the stage.", modified);
            var coreArc = ArcArchive.Parse(coreOriginal);
            byte[] startBytes = ps.Serialize();
            var list = coreArc.Entries.Select(e => e.Key == ps.Entry.Key ? ArcWriteEntry.Replace(e, startBytes) : ArcWriteEntry.Preserve(coreArc, e)).ToList();
            try { ArcWriter.WriteAtomic(coreOut, ArcWriter.Build(list)); coreBuilt = coreOut; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { return new BuildResult(false, outFile, $"Write of {PlayerStartSet.ArchiveName} failed: {ex.Message}", modified); }
            var coreReport = ArcIntegrity.Compare(coreOriginal, File.ReadAllBytes(coreOut));
            coreOk = coreReport.OnlyExpectedChanges(new HashSet<string> { ps.Entry.Key });
            log.AppendLine($"{PlayerStartSet.ArchiveName}: 1 entry replaced ({ps.Entry.Path}); other entries {(coreOk ? "identical" : "CHANGED")}.");
            log.AppendLine($"{PlayerStartSet.ArchiveName} output SHA-256: {coreReport.RebuiltSha256}");
        }
        else if (File.Exists(coreOut))
        {
            File.Delete(coreOut); // stale output of an earlier build; this build leaves CoreResource alone
            log.AppendLine($"Removed {PlayerStartSet.ArchiveName} from an earlier build (no start edits now).");
        }

        // Reunion data: sNNNSub.arc with only the edited mercedc resources replaced.
        string subName = StageDocument.SubArchiveName(stage.StageId);
        string subOut = Path.Combine(outDir, subName);
        bool subOk = true;
        string? subBuilt = null;
        var subModified = new List<string>();
        if (stage.SubArchive is not null && stage.SubIsDirty)
        {
            byte[] subOriginal = File.ReadAllBytes(stage.SubArchivePath!);
            if (ArcIntegrity.Sha256Hex(subOriginal) != stage.SubArchiveSha256)
                return new BuildResult(false, outFile, $"{subName} changed on disk since it was opened. Reopen the stage.", modified);
            byte[] subBytes = stage.BuildSubArchive(out subModified)!;
            try { ArcWriter.WriteAtomic(subOut, subBytes); subBuilt = subOut; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { return new BuildResult(false, outFile, $"Write of {subName} failed: {ex.Message}", modified); }
            var subReport = ArcIntegrity.Compare(subOriginal, File.ReadAllBytes(subOut));
            subOk = subReport.OnlyExpectedChanges(subModified.ToHashSet());
            log.AppendLine($"{subName} (Reunion): {subModified.Count} entr{(subModified.Count == 1 ? "y" : "ies")} replaced; other entries {(subOk ? "identical" : "CHANGED")}.");
            foreach (var m in subModified) log.AppendLine($"  {m}");
            log.AppendLine($"{subName} output SHA-256: {subReport.RebuiltSha256}");
        }
        else if (File.Exists(subOut))
        {
            File.Delete(subOut);
            log.AppendLine($"Removed {subName} from an earlier build (no Reunion edits now).");
        }

        // Verification by reopening from disk.
        byte[] reread = File.ReadAllBytes(outFile);
        var report = ArcIntegrity.Compare(original, reread);
        log.Append(report.ToText());
        bool ok = report.OnlyExpectedChanges(modified.ToHashSet()) && coreOk && subOk;

        int checkedStarts = 0, checkedLights = 0;
        int checkedEntities = 0, checkedGroups = 0, checkedAreas = 0, checkedKills = 0;
        StageDocument? reopened = null;
        try { reopened = StageDocument.Open(outFile, stage.StageId, subBuilt ?? stage.SubArchivePath ?? ""); }
        catch (Exception ex) when (ex is ArcFormatException or XfsFormatException or InvalidDataException)
        { ok = false; log.AppendLine($"Rebuilt archive does not reopen: {ex.Message}"); }
        if (reopened is not null)
        {
            var byId = reopened.Entities.ToDictionary(e => e.Id);
            foreach (var e in stage.Entities.Where(e => e.IsModified))
            {
                if (!byId.TryGetValue(e.Id, out var r)) { ok = false; log.AppendLine($"MISSING {e.Id}"); continue; }
                var problems = new List<string>();
                if (r.Position != e.Position || r.Angle != e.Angle) problems.Add("transform");
                if (r.UnitClass != e.UnitClass) problems.Add("unit class");
                if (r.ItemId != e.ItemId) problems.Add("item id");
                if (r.SpawnRefs.Count != e.SpawnRefs.Count) problems.Add($"spawn references {r.SpawnRefs.Count} != {e.SpawnRefs.Count}");
                foreach (var f in e.Info.Fields)
                    if (f.Values is [byte[] b] && r.Info.Field(f.Def.Name)?.Values is [byte[] rb] && !b.AsSpan().SequenceEqual(rb))
                        problems.Add(f.Def.Name);
                if (problems.Count > 0) { ok = false; log.AppendLine($"MISMATCH {e.Id}: {string.Join(", ", problems)}"); continue; }
                checkedEntities++;
            }
            foreach (var g in stage.SpawnGroups.Where(g => g.IsModified))
            {
                var rg = reopened.SpawnGroups.FirstOrDefault(x => x.Id == g.Id);
                var bad = rg is null ? ["missing"] : g.ChangedFields.Where(f => rg.Get(f) != g.Get(f)).ToList();
                if (rg is not null && rg.Stock.Count != g.Stock.Count) bad.Add("stock list");
                if (bad.Count > 0) { ok = false; log.AppendLine($"MISMATCH spawn group {g.Id}: {string.Join(", ", bad)}"); continue; }
                checkedGroups++;
            }
            foreach (var a in stage.TriggerAreas.Where(a => a.IsModified))
            {
                var ra = reopened.TriggerAreas.FirstOrDefault(x => x.Id == a.Id);
                if (ra is null || TriggerArea.BoxFieldNames.Any(f => !ra.Raw(f).AsSpan().SequenceEqual(a.Raw(f))))
                { ok = false; log.AppendLine($"MISMATCH trigger area {a.Id}"); continue; }
                checkedAreas++;
            }
            foreach (var k in stage.KillTriggers.Where(k => k.IsModified))
            {
                var rk = reopened.KillTriggers.FirstOrDefault(x => x.Id == k.Id);
                if (rk is null || rk.Kills != k.Kills) { ok = false; log.AppendLine($"MISMATCH kill trigger {k.Id}"); continue; }
                checkedKills++;
            }
            if (stage.PlayerStarts is { IsModified: true } sp)
            {
                if (reopened.PlayerStarts is not { } rp || rp.Starts.Count != sp.Starts.Count) { ok = false; log.AppendLine("MISMATCH player starts: not readable from the built CoreResource.arc"); }
                else foreach (var s in sp.Starts.Where(s => s.IsModified))
                {
                    var r = rp.Starts[s.Index];
                    if (r.Position != s.Position || r.Angle != s.Angle) { ok = false; log.AppendLine($"MISMATCH {s.Id}"); continue; }
                    checkedStarts++;
                }
            }
            if (stage.Lighting is { IsModified: true } sl)
            {
                var rl = reopened.Lighting;
                foreach (var l in sl.Links)
                {
                    var r = rl?.Links.FirstOrDefault(x => x.Entry.Key == l.Entry.Key);
                    if (r is null || !r.Original.AsSpan().SequenceEqual(l.Current.Data)) { ok = false; log.AppendLine($"MISMATCH lighting {l.Entry.Path}"); continue; }
                    checkedLights++;
                }
            }
            if (reopened.Entities.Count != stage.Entities.Count)
            { ok = false; log.AppendLine($"Entity count {reopened.Entities.Count} != {stage.Entities.Count}"); }
            var newWarnings = reopened.Warnings.Except(stage.Warnings).ToList();
            if (newWarnings.Count != 0)
            { ok = false; foreach (var w in newWarnings.Take(10)) log.AppendLine($"NEW WARNING after rebuild: {w}"); }
        }
        log.AppendLine($"Edited entities verified after reopening: {checkedEntities}");
        if (checkedGroups > 0) log.AppendLine($"Edited spawn groups verified after reopening: {checkedGroups}");
        if (checkedKills > 0) log.AppendLine($"Edited kill triggers verified after reopening: {checkedKills}");
        if (checkedAreas > 0) log.AppendLine($"Edited trigger areas verified after reopening: {checkedAreas}");
        if (checkedStarts > 0) log.AppendLine($"Edited player starts verified after reopening: {checkedStarts}");
        if (checkedLights > 0) log.AppendLine($"Lighting files verified after reopening: {checkedLights}");
        log.AppendLine($"Output SHA-256: {report.RebuiltSha256}");
        log.AppendLine(ok ? "BUILD VERIFIED" : "BUILD VERIFICATION FAILED");
        if (!ok)
        {
            try { File.Delete(outFile); if (coreBuilt is not null) File.Delete(coreBuilt); if (subBuilt is not null) File.Delete(subBuilt); log.AppendLine("Failed output removed."); }
            catch (IOException ex) { log.AppendLine($"Could not remove failed output: {ex.Message}"); }
        }
        return new BuildResult(ok, outFile, log.ToString(), modified.Concat(subModified).ToList())
            { CoreArchive = ok ? coreBuilt : null, SubArchive = ok ? subBuilt : null };
    }
}
