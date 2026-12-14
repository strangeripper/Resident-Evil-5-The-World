using System.Diagnostics;
using System.Text;
using RE5Editor.Core.Arc;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Integrity;
using RE5Editor.Core.Stage;
using RE5Editor.Core.Xfs;

// RE5 Stage Editor command-line tools. Read-only with respect to the game directory:
// every output path is checked to be outside it.
return Cli.Run(args);

static class Cli
{
    public static int Run(string[] args)
    {
        if (args.Length == 0) return Usage();
        try
        {
            return args[0] switch
            {
                "arc-list" when args.Length >= 2 => ArcList(args[1]),
                "arc-scan" when args.Length >= 2 => ArcScan(args[1]),
                "arc-rebuild" when args.Length >= 3 => ArcRebuild(args[1], args[2], args.Contains("--recompress")),
                "xfs-scan" when args.Length >= 2 => XfsScan(args[1]),
                "xfs-dump" when args.Length >= 3 => XfsDump(args[1], args[2]),
                "stage-info" when args.Length >= 3 => StageInfo(args[1], args[2]),
                "move-test" when args.Length >= 4 => MoveTest(args[1], args[2], args[3]),
                "item-audit" when args.Length >= 2 => ItemAudit(args[1..]),
                "encounter-test" when args.Length >= 4 => EncounterTest(args[1], args[2], args[3], args.Contains("--hp")),
                "placement-audit" when args.Length >= 3 => PlacementAudit(args[1], args[2]),
                "encounter-summary" when args.Length >= 3 => Summary(args[1], args[2]),
                "start-scan" when args.Length >= 2 => StartScan(args[1]),
                "start-test" when args.Length >= 7 => StartTest(args[1], args[2], args[3], float.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture), float.Parse(args[5], System.Globalization.CultureInfo.InvariantCulture), float.Parse(args[6], System.Globalization.CultureInfo.InvariantCulture)),
                "remix-test" when args.Length >= 4 => RemixTest(args[1], args[2], int.Parse(args[3]), args.Skip(4).ToArray()),
                "mod-conflicts" when args.Length >= 3 => ModConflictCheck(args[1], args[2..]),
                "fsm-graph" when args.Length >= 3 => FsmGraphDump(args[1], args[2]),
                "kill-test" when args.Length >= 5 => KillTest(args[1], args[2], args[3], args[4]),
                "kill-scan" when args.Length >= 2 => KillScan(args[1..]),
                "area-test" when args.Length >= 5 => AreaTest(args[1], args[2], args[3], args[4]),
                "trigger-scan" when args.Length >= 2 => TriggerScan(args[1..]),
                "pose-scan" when args.Length >= 2 => PoseScan(args[1..]),
                "nav-audit" when args.Length >= 2 => NavAudit(args[1..]),
                "overlay-scan" when args.Length >= 2 => OverlayScan(args[1..]),
                "item-test" when args.Length >= 3 => ItemTest(args[1], args[2]),
                "spawn-test" when args.Length >= 4 => SpawnTest(args[1], args[2], args[3]),
                "unit-classes" when args.Length >= 2 => UnitClasses(args[1]),
                "info-fields" when args.Length >= 3 => InfoFields(args[1], args[2]),
                "str-find" when args.Length >= 3 => StrFind(args[1], args[2..]),
                "tex-bmp" when args.Length >= 4 => TexBmp(args[1], args[2], args[3]),
                "model-parts" when args.Length >= 3 => ModelParts(args[1], args[2]),
                "fever-test" when args.Length >= 3 => FeverTest(args[1], args[2]),
                "lineup-scan" when args.Length >= 2 => LineupScan(args[1]),
                "newkind-scan" when args.Length >= 4 => NewKindScan(args[1], args[2], args[3]),
                "xfs-schema-check" when args.Length >= 2 => XfsSchemaCheck(args[1]),
                "lineup-test" when args.Length >= 5 => LineupTest(args[1], args[2], args[3], args[4]),
                "bonus-test" when args.Length >= 4 => BonusTest(args[1], args[2], args[3], args.Length > 4 ? args[4] : "merce"),
                "light-scan" when args.Length >= 2 => LightScan(args[1]),
                "light-test" when args.Length >= 4 => LightTest(args[1], args[2], args[3..]),
                "arc-extract" when args.Length >= 4 => ArcExtract(args[1], int.Parse(args[2]), args[3]),
                "arc-hex" when args.Length >= 3 => ArcHex(args[1], int.Parse(args[2]), args.Length > 3 ? int.Parse(args[3]) : 64),
                "skin-scan" when args.Length >= 2 => SkinScan(args[1]),
                "montage-scan" when args.Length >= 2 => MontageScan(args[1..]),
                "field-scan" when args.Length >= 3 => FieldScan(args[1], args[2..]),
                "spawn-refs" when args.Length >= 2 => SpawnRefs(args[1..]),
                "add-all" when args.Length >= 3 => AddAll(args[1], args[2..]),
                "story-kinds" when args.Length >= 2 => StoryKinds(args[1..]),
                "cross-kind-test" when args.Length >= 7 => CrossKindTest(args[1], args[2], args[3], args[4], args[5], args[6]),
                "arc-grep" when args.Length >= 3 => ArcGrep(args[1], args[2..]),
                "new-file-test" when args.Length >= 7 => NewFileTest(args[1], args[2], args[3], args[4], args[5], args[6]),
                "group-places" when args.Length >= 2 => GroupPlaces(args[1]),
                "story-diag" when args.Length >= 4 => StoryDiag(args[1], args[2], args[3]),
                "near-start" when args.Length >= 2 => NearStart(args[1]),
                "fsm-starts" when args.Length >= 2 => FsmStarts(args[1..]),
                "story-triggers" when args.Length >= 2 => StoryTriggersReport(args[1..]),
                "fsm-actions" when args.Length >= 2 => FsmActions(args[1..]),
                "story-add" when args.Length >= 5 => StoryAdd(args[1], args[2], args[3], args[4], args.Length > 5 ? args[5] : null),
                "story-donors" when args.Length >= 3 => StoryDonorsDump(args[1], args[2]),
                "box-test" when args.Length >= 6 => BoxTest(args[1], args[2], args[3], args[4], args[5]),
                "story-retype-group" when args.Length >= 5 => StoryRetypeGroup(args[1], args[2], args[3], args[4]),
                "build-check" when args.Length >= 3 => BuildCheck(args[1], args[2..]),
                "story-scan" when args.Length >= 3 => StoryScan(args[1], args[2]),
                "story-units" when args.Length >= 2 => StoryUnits(args[1]),
                "marker-scan" when args.Length >= 2 => MarkerScan(args[1], args.Contains("--fallback")),
                "light-tree" when args.Length >= 2 => LightTree(args[1]),
                "workspace-test" when args.Length >= 3 => WorkspaceTest(args[1], args[2]),
                "model-sizes" when args.Length >= 3 => ModelSizes(args[1], args[2]),
                "cutscene-scan" when args.Length >= 2 => CutsceneScan(args[1]),
                "story-health-pack" when args.Length >= 4 => StoryHealthPack(args[1], args[2], args[3], args.Length > 4 ? args[4] : "s1"),
                "spawn-groups" when args.Length >= 2 => SpawnGroups(args[1..]),
                "unit-scan" when args.Length >= 2 => UnitScan(args[1..]),
                "tex-scan" when args.Length >= 2 => TexScan(args[1..]),
                "prop-add-test" when args.Length >= 5 => PropAddTest(args[1], args[2], args[3], args[4].Split(','), args.Length > 5 ? args[5] : "merce"),
                "item-add-test" when args.Length >= 5 => ItemAddTest(args[1], args[2], args[3], args[4].Split(','), args.Length > 5 ? args[5] : "merce"),
                "start-mark-test" when args.Length >= 5 => StartMarkTest(args[1], args[2], args[3], args[4..]),
                "start-ground" when args.Length >= 3 => StartGround(args[1], args[2]),
                "start-id-test" when args.Length >= 5 => StartIdTest(args[1], args[2], args[3], args[4..]),
                "add-test" when args.Length >= 5 => AddTest(args[1], args[2], args[3], args[4], args.Length > 5 ? args[5] : "merce", args.Length > 6 ? args[6] : null),
                "skin-test" when args.Length >= 6 => SkinTest(args[1], args[2], args[3], args[4], uint.Parse(args[5]), args.Length > 6 ? int.Parse(args[6]) : 8, args.Length > 7 ? args[7] : "merce"),
                "cluster-test" when args.Length >= 4 => ClusterTest(args[1], args[2], args[3], args.Length > 4 ? args[4] : "merce"),
                _ => Usage(),
            };
        }
        catch (Exception ex) when (ex is ArcFormatException or XfsFormatException or IOException or InvalidOperationException)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 2;
        }
    }

    static int Usage()
    {
        Console.Error.WriteLine("""
            usage:
              arc-list <file.arc>                       list entries
              arc-scan <dir>                            decode every entry of every .arc in dir
              arc-rebuild <in.arc> <out.arc> [--recompress]
                                                        rebuild through ArcWriter and verify all payloads
              xfs-scan <dir>                            parse + re-serialize every XFS resource, require byte equality
              xfs-dump <file.arc> <entry path>          print an XFS resource as a tree
            """);
        return 1;
    }

    static void GuardOutput(string path)
    {
        string full = Path.GetFullPath(path);
        if (full.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Refusing to write inside a Steam game directory.");
    }

    static int ArcList(string path)
    {
        var arc = ArcArchive.Open(path);
        Console.WriteLine($"version {arc.Version}, {arc.Entries.Count} entries");
        foreach (var e in arc.Entries)
            Console.WriteLine($"{e.Index,5} {e.TypeName,-22} {e.CompressedSize,10} {e.DecompressedSize,10} f{e.Flags} {e.Path}");
        return 0;
    }

    static int ArcScan(string dir)
    {
        var sw = Stopwatch.StartNew();
        int files = 0, entries = 0, failures = 0;
        var flags = new Dictionary<uint, int>();
        var notArc = new List<string>();
        foreach (var f in Directory.EnumerateFiles(dir, "*.arc", SearchOption.AllDirectories).Order())
        {
            ArcArchive arc;
            try { arc = ArcArchive.Open(f); }
            catch (ArcFormatException ex) { notArc.Add($"{Path.GetFileName(f)}: {ex.Message}"); continue; }
            files++;
            foreach (var e in arc.Entries)
            {
                entries++;
                flags[e.Flags] = flags.GetValueOrDefault(e.Flags) + 1;
                try { arc.Extract(e); }
                catch (Exception ex) when (ex is ArcFormatException or InvalidDataException)
                { failures++; Console.WriteLine($"FAIL {Path.GetFileName(f)} {e.Path}: {ex.Message}"); }
            }
        }
        Console.WriteLine($"archives {files}, entries {entries}, decode failures {failures}, {sw.Elapsed.TotalSeconds:F1}s");
        Console.WriteLine("flags: " + string.Join(", ", flags.Select(kv => $"{kv.Key}={kv.Value}")));
        foreach (var n in notArc) Console.WriteLine($"skipped {n}");
        return failures == 0 ? 0 : 3;
    }

    static int ArcRebuild(string input, string output, bool recompress)
    {
        GuardOutput(output);
        byte[] original = File.ReadAllBytes(input);
        var arc = ArcArchive.Parse(original);
        var list = arc.Entries.Select(e => recompress
            ? ArcWriteEntry.Replace(e, arc.Extract(e))
            : ArcWriteEntry.Preserve(arc, e)).ToList();
        byte[] rebuilt = ArcWriter.Build(list);
        ArcWriter.WriteAtomic(output, rebuilt);
        var report = ArcIntegrity.Compare(original, File.ReadAllBytes(output));
        Console.Write(report.ToText());
        bool ok = report.OnlyExpectedChanges(new HashSet<string>());
        Console.WriteLine(ok ? "RESULT: all payloads identical" : "RESULT: UNEXPECTED DIFFERENCES");
        Console.WriteLine($"byte-identical file: {report.OriginalSha256 == report.RebuiltSha256}");
        return ok ? 0 : 4;
    }

    static int XfsScan(string dir)
    {
        int total = 0, ok = 0;
        var failures = new Dictionary<string, int>();
        var byType = new SortedDictionary<string, int>();
        foreach (var f in Directory.EnumerateFiles(dir, "*.arc", SearchOption.AllDirectories).Order())
        {
            ArcArchive arc;
            try { arc = ArcArchive.Open(f); } catch (ArcFormatException) { continue; }
            foreach (var e in arc.Entries)
            {
                byte[] data = arc.Extract(e);
                if (!XfsDocument.IsXfs(data)) continue;
                total++;
                try
                {
                    var doc = XfsDocument.Parse(data);
                    if (!doc.Serialize().AsSpan().SequenceEqual(data))
                        throw new XfsFormatException("re-serialized bytes differ");
                    ok++;
                    byType[e.TypeName] = byType.GetValueOrDefault(e.TypeName) + 1;
                }
                catch (XfsFormatException ex)
                {
                    string key = System.Text.RegularExpressions.Regex.Replace(ex.Message, "0x[0-9A-F]+", "#") + $" [{e.TypeName}]";
                    if (failures.TryGetValue(key, out int c)) failures[key] = c + 1;
                    else { failures[key] = 1; Console.WriteLine($"FAIL {Path.GetFileName(f)} {e.Path} [{e.TypeName}]: {ex.Message}"); }
                }
            }
        }
        Console.WriteLine($"XFS resources {total}, round-trip identical {ok}, failed {total - ok}");
        foreach (var kv in byType) Console.WriteLine($"  {kv.Key}: {kv.Value}");
        foreach (var kv in failures.OrderByDescending(k => k.Value)) Console.WriteLine($"  {kv.Value} x {kv.Key}");
        return total == ok ? 0 : 5;
    }

    /// <summary>
    /// Controlled modification: moves merce s400_em00 #1 (rooftop majini) next to #0 (central barrels),
    /// builds through the same ModBuilder the editor uses, and verifies the output by reopening it.
    /// </summary>
    static int MoveTest(string arcPath, string stageId, string outRoot)
    {
        GuardOutput(outRoot);
        var doc = StageDocument.Open(arcPath, stageId);
        var anchor = doc.Entities.Single(e => e.Id == $@"stage\{stageId}\soft\merce\{stageId}_em00#0");
        var mover = doc.Entities.Single(e => e.Id == $@"stage\{stageId}\soft\merce\{stageId}_em00#1");
        var target = anchor.Position + new System.Numerics.Vector3(150, 0, 0);
        float? ground = GroundBelow(doc.LoadGeometry(), target);
        if (ground is { } gy) target.Y = gy;
        Console.WriteLine($"anchor {anchor.DisplayName} at {anchor.Position}");
        Console.WriteLine($"moving {mover.DisplayName} from {mover.Position} to {target} (ground {(ground is null ? "not found" : ground.Value.ToString("F2"))})");
        mover.Position = target;
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        if (!result.Success) return 6;

        // Byte-level diff of the modified resource.
        var orig = doc.Layouts.Single(l => l.Entry.Path == mover.SourceEntry).OriginalBytes;
        var rebuilt = ArcArchive.Open(result.OutputArchive);
        var mod = rebuilt.Extract(rebuilt.Find(mover.SourceEntry, ResourceTypes.Layout)!);
        Console.WriteLine($"{mover.SourceEntry}: {orig.Length} -> {mod.Length} bytes");
        for (int i = 0; i < Math.Min(orig.Length, mod.Length); i++)
            if (orig[i] != mod[i]) Console.WriteLine($"  0x{i:X4}: {orig[i]:X2} -> {mod[i]:X2}");
        return 0;
    }

    /// <summary>Moves every start-spawn merce enemy (except em00 #0 and chickens) into a ring around em00 #0.</summary>
    /// <summary>
    /// In-game test M13: every <paramref name="unit"/> enemy of the mode gets skin <paramref name="skin"/> (a crowd of identical
    /// clones), and <paramref name="add"/> more are added through the catalogue command in a ring around player start 1, on the navmesh.
    /// </summary>
    static int SkinTest(string arcPath, string stageId, string outRoot, string unit, uint skin, int add, string variant)
    {
        GuardOutput(outRoot);
        var doc = StageDocument.Open(arcPath, stageId);
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var all = doc.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy && e.UnitClass == unit).ToList();
        foreach (var e in all) e.Info.Require("mMontageNo").Values[0] = BitConverter.GetBytes(skin);
        Console.WriteLine($"{all.Count} × {unit} in {variant} set to skin {skin}");
        var center = doc.PlayerStarts?.Starts.FirstOrDefault()?.Position
                     ?? (doc.Entities.FirstOrDefault(e => e.Variant == variant && e.SpawnsAtStart) ?? doc.Entities.First(e => e.Variant == variant && e.Kind == EntityKind.Enemy)).Position;
        int added = 0;
        for (int i = 0; i < add; i++)
        {
            double a = 2 * Math.PI * i / add;
            var t = center + new System.Numerics.Vector3((float)(450 * Math.Cos(a)), 0, (float)(450 * Math.Sin(a)));
            for (int k = 0; k < 10 && nav is not null && !nav.IsOnMesh(t); k++) t = center + (t - center) * 0.85f;
            if (nav?.SurfaceNear(t.X, t.Z, t.Y) is { } sy) t.Y = sy;
            if (nav is not null && !nav.IsOnMesh(t)) { Console.WriteLine($"  skip {t}: off navmesh"); continue; }
            var cmd = RE5Editor.Core.Editing.AddEnemyCommand.Create(doc, variant, unit, skin, t);
            cmd.Do();
            Console.WriteLine($"  added {cmd.Created!.Id} at {t}, skin {cmd.Created.Info.GetInteger("mMontageNo")}, at start {cmd.Created.SpawnsAtStart}");
            added++;
        }
        Console.WriteLine($"{added} added around player start {center}");
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>
    /// In-game test M14: adds enemies through the Enemy Catalogue command, also types that are not on the map (type data from
    /// their original record on another stage). spec = "unit:skin:count,…" (skin -1 = game picks). Ring around player start 1,
    /// on the navmesh. Game Archive folder for type data: RE5_GAME_DIR\nativePC_MT\Image\Archive or the Steam default.
    /// </summary>
    static int AddTest(string arcPath, string stageId, string outRoot, string spec, string variant, string? nearGroup = null)
    {
        GuardOutput(outRoot);
        string game = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(Path.Combine(game, "nativePC_MT", "Image", "Archive"));
        var doc = StageDocument.Open(arcPath, stageId);
        doc.ExternalTemplate = lib.Find;
        doc.StoryScriptTemplate = lib.StoryScript;
        doc.StoryLayoutTemplate = lib.StoryLayout;
        doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        // Optional: ring around the members of a spawn group (FSM name or "FSM/param") instead of the player start.
        var groupMembers = nearGroup is null ? null : doc.SpawnGroups.Where(g => g.FsmName == nearGroup || $"{g.FsmName}/{g.ParamName}" == nearGroup)
                                                         .SelectMany(doc.StockEntities)
                                                         .Concat(doc.Entities.Where(e => e.Kind == EntityKind.Enemy && e.GroupName == nearGroup)).ToList();
        if (groupMembers is { Count: 0 }) { Console.Error.WriteLine($"error: no group {nearGroup}"); return 2; }
        var center = groupMembers is not null ? groupMembers.Aggregate(System.Numerics.Vector3.Zero, (a, e) => a + e.Position) / groupMembers.Count
                     : doc.PlayerStarts?.Starts.FirstOrDefault()?.Position
                     ?? (doc.Entities.FirstOrDefault(e => e.Variant == variant && e.SpawnsAtStart) ?? doc.Entities.First(e => e.Variant == variant && e.Kind == EntityKind.Enemy)).Position;
        var items = spec.Split(',').Select(x => x.Split(':')).SelectMany(x => Enumerable.Repeat((Unit: x[0], Skin: int.Parse(x[1]) < 0 ? RE5Editor.Core.Editing.AddEnemyCommand.RandomSkin : uint.Parse(x[1])), int.Parse(x[2]))).ToList();
        for (int i = 0; i < items.Count; i++)
        {
            double a = 2 * Math.PI * i / items.Count;
            float r = groupMembers is null ? 350 + 150 * (i % 2) : 150 + 100 * (i % 2);
            var t = center + new System.Numerics.Vector3((float)(r * Math.Cos(a)), 0, (float)(r * Math.Sin(a)));
            for (int k = 0; k < 12 && nav is not null && !nav.IsOnMesh(t); k++) t = center + (t - center) * 0.85f;
            if (nav?.SurfaceNear(t.X, t.Z, t.Y) is { } sy) t.Y = sy;
            if (nav is not null && !nav.IsOnMesh(t)) { Console.WriteLine($"  skip {items[i].Unit} at {t}: off navmesh"); continue; }
            var cmd = RE5Editor.Core.Editing.AddEnemyCommand.Create(doc, variant, items[i].Unit, items[i].Skin, t);
            cmd.Do();
            var e = cmd.Created!;
            Console.WriteLine($"  joins {string.Join(",", e.SpawnTables.Distinct())}");
            Console.WriteLine($"  {e.Id,-40} {e.UnitClass,-8} from {(cmd.FromOtherStage ? e.OriginalUnitClass + " record + other stage" : "same type")}, skin {e.Info.GetInteger("mMontageNo")}, life {e.Info.GetInteger("mLife")}, at start {e.SpawnsAtStart}, {t}");
        }
        foreach (var l in lib.Log) Console.WriteLine("  " + l);
        // Project round trip: save the edits, reopen the pristine stage, apply, and compare every added record.
        var proj = new RE5Editor.Core.Project.EditorProject { StageId = stageId, SourceArchiveSha256 = doc.ArchiveSha256 };
        proj.CaptureFrom(doc);
        string pj = Path.Combine(Path.GetTempPath(), $"re5axis_roundtrip_{Environment.ProcessId}.axis");
        proj.Save(pj);
        var doc2 = StageDocument.Open(arcPath, stageId);
        doc2.ExternalTemplate = lib.Find;
        doc2.StoryScriptTemplate = lib.StoryScript;
        doc2.StoryLayoutTemplate = lib.StoryLayout; doc2.StoryAreaScriptTemplate = lib.StoryAreaScript;
        doc2.StoryAreaScriptTemplate = lib.StoryAreaScript;
        var problems = RE5Editor.Core.Project.EditorProject.Load(pj).ApplyTo(doc2);
        int same = 0, diff = 0;
        foreach (var e in doc.Entities.Where(e => e.IsAdded))
        {
            var e2 = doc2.Entities.FirstOrDefault(x => x.Id == e.Id);
            bool eq = e2 is not null && e2.UnitClass == e.UnitClass && e2.SpawnsAtStart == e.SpawnsAtStart && e2.Position == e.Position
                      && e.Info.Fields.Zip(e2.Info.Fields).All(p => p.First.Values.Count == p.Second.Values.Count
                          && p.First.Values.Zip(p.Second.Values).All(v => v.First is not byte[] a || (v.Second is byte[] b && a.SequenceEqual(b))));
            if (eq) same++; else { diff++; Console.WriteLine($"  round trip differs: {e.Id}"); }
        }
        Console.WriteLine($"Project round trip: {same} added records identical, {diff} differ, {problems.Count} problems{(problems.Count > 0 ? ": " + string.Join("; ", problems) : "")}");
        File.Delete(pj);
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>
    /// In-game test M15: which of the 8 Mercenaries start points each mode uses, plus health (M4). Around start point k
    /// (unchanged) a ring of k+1 identical enemies (uEm14, skin 8, health 1) is added in each listed game mode; the player
    /// counts the ring they start in. Rings are kept on the navmesh.
    /// </summary>
    static int StartIdTest(string arcPath, string stageId, string outRoot, string[] variants)
    {
        GuardOutput(outRoot);
        string game = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(Path.Combine(game, "nativePC_MT", "Image", "Archive"));
        var doc = StageDocument.Open(arcPath, stageId);
        doc.ExternalTemplate = lib.Find;
        doc.StoryScriptTemplate = lib.StoryScript;
        doc.StoryLayoutTemplate = lib.StoryLayout;
        doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var starts = doc.PlayerStarts?.Starts ?? throw new InvalidOperationException("CoreResource.arc not found next to the stage archive.");
        foreach (var v in variants)
        {
            int added = 0, skipped = 0;
            foreach (var st in starts)
            {
                int n = st.Index + 1;
                for (int i = 0; i < n; i++)
                {
                    double a = 2 * Math.PI * i / n + 0.3;
                    var t = st.Position + new System.Numerics.Vector3((float)(260 * Math.Cos(a)), 0, (float)(260 * Math.Sin(a)));
                    for (int k = 0; k < 12 && nav is not null && !nav.IsOnMesh(t); k++) t = st.Position + (t - st.Position) * 0.85f;
                    if (nav?.SurfaceNear(t.X, t.Z, t.Y) is { } sy) t.Y = sy;
                    if (nav is not null && !nav.IsOnMesh(t)) { skipped++; continue; }
                    var cmd = RE5Editor.Core.Editing.AddEnemyCommand.Create(doc, v, "uEm14", 7, t);
                    cmd.Do();
                    cmd.Created!.Info.SetInteger("mLife", 1);
                    added++;
                }
            }
            Console.WriteLine($"{v}: {added} added in rings of 1..{starts.Count} around the start points, {skipped} off the navmesh");
        }
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>For each player start: navmesh heights and geometry heights at its x/z (is it on a roof, above the walkable floor?).</summary>
    static int StartGround(string arcPath, string stageId)
    {
        var doc = StageDocument.Open(arcPath, stageId);
        var meshes = doc.LoadGeometry();
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        foreach (var st in doc.PlayerStarts?.Starts ?? [])
        {
            var p = st.Position;
            var navH = nav?.HeightsAt(p.X, p.Z).Order().Select(h => h.ToString("0")) ?? [];
            Console.WriteLine($"start {st.Index + 1}: ({p.X:0}, {p.Y:0}, {p.Z:0})  navmesh at x/z: [{string.Join(", ", navH)}]  on navmesh: {nav?.IsOnMesh(p)}  ground below: {GroundBelow(meshes, p + new System.Numerics.Vector3(0, 50, 0))?.ToString("0") ?? "-"}");
        }
        return 0;
    }

    /// <summary>
    /// In-game test M15b: which start point each mode uses, with markers that do not move: around start point k a circle of
    /// k+1 time bonus hourglasses (copies of the mode's uOm0100), radius 150, in every listed mode.
    /// </summary>
    static int StartMarkTest(string arcPath, string stageId, string outRoot, string[] variants)
    {
        GuardOutput(outRoot);
        var doc = StageDocument.Open(arcPath, stageId);
        var starts = doc.PlayerStarts?.Starts ?? throw new InvalidOperationException("CoreResource.arc not found next to the stage archive.");
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        foreach (var v in variants)
        {
            var src = doc.Entities.FirstOrDefault(e => e.Variant == v && !e.IsAdded && e.UnitClass == "uOm0100" && StageDocument.CanDuplicate(e));
            if (src is null) { Console.WriteLine($"{v}: no time bonus to copy"); continue; }
            int n = 0;
            foreach (var st in starts)
                for (int i = 0; i <= st.Index; i++)
                {
                    double a = 2 * Math.PI * i / (st.Index + 1);
                    var t = st.Position + new System.Numerics.Vector3((float)(150 * Math.Cos(a)), 0, (float)(150 * Math.Sin(a)));
                    if (nav?.SurfaceNear(t.X, t.Z, st.Position.Y) is { } sy && MathF.Abs(sy - st.Position.Y) < 60) t.Y = sy; else t = t with { Y = st.Position.Y };
                    var cmd = new RE5Editor.Core.Editing.DuplicateEntitiesCommand(doc, [src], t - src.Position);
                    cmd.Do(); n++;
                }
            Console.WriteLine($"{v}: {n} hourglasses copied from {src.Id} (circles of 1..{starts.Count} around the start points)");
        }
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>In-game test M16: the listed item types (through the Item Catalogue command) in a ring around player start 1.</summary>
    static int ItemAddTest(string arcPath, string stageId, string outRoot, string[] units, string variant)
    {
        GuardOutput(outRoot);
        var doc = StageDocument.Open(arcPath, stageId);
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var c = doc.PlayerStarts?.Starts.FirstOrDefault()?.Position ?? throw new InvalidOperationException("CoreResource.arc not found next to the stage archive.");
        for (int i = 0; i < units.Length; i++)
        {
            double a = 2 * Math.PI * i / units.Length;
            var t = c + new System.Numerics.Vector3((float)(220 * Math.Cos(a)), 0, (float)(220 * Math.Sin(a)));
            for (int k = 0; k < 12 && nav is not null && !nav.IsOnMesh(t); k++) t = c + (t - c) * 0.85f;
            if (nav?.SurfaceNear(t.X, t.Z, c.Y) is { } sy && MathF.Abs(sy - c.Y) < 80) t.Y = sy; else t = t with { Y = c.Y };
            var cmd = RE5Editor.Core.Analysis.AddItemCommand.Create(doc, variant, units[i], t);
            cmd.Do();
            var e = cmd.Created!;
            Console.WriteLine($"  {e.Id,-40} {e.UnitClass,-8} {RE5Editor.Core.Analysis.ItemCatalog.NameOf(e.UnitClass),-36} ItemId {e.Info.Children("mItemSet").First().GetInteger("ItemId")}  {t}");
        }
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>
    /// Experiment: does the game load a layout file the map never had? Copies <paramref name="tplEntry"/> from
    /// <paramref name="tplArc"/> into the map as <paramref name="newName"/> and puts its records in a ring around start 1.
    /// </summary>
    static int NewFileTest(string arcPath, string stageId, string outRoot, string tplArc, string tplEntry, string newName)
    {
        GuardOutput(outRoot);
        var doc = StageDocument.Open(arcPath, stageId);
        var c = doc.PlayerStarts?.Starts.FirstOrDefault()?.Position ?? throw new InvalidOperationException("CoreResource.arc not found next to the stage archive.");
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var ta = RE5Editor.Core.Arc.ArcArchive.Open(tplArc);
        var te = ta.Entries.First(x => x.Path.Equals(tplEntry, StringComparison.OrdinalIgnoreCase));
        var xd = RE5Editor.Core.Xfs.XfsDocument.Parse(ta.Extract(te));
        var list = xd.Root.Require("mSetInfos").Values;
        int n = list.Count;
        for (int i = 0; i < n; i++)
        {
            double a = 2 * Math.PI * i / n;
            var t = c + new System.Numerics.Vector3((float)(250 * Math.Cos(a)), 0, (float)(250 * Math.Sin(a)));
            for (int k = 0; k < 12 && nav is not null && !nav.IsOnMesh(t); k++) t = c + (t - c) * 0.85f;
            t = nav?.SurfaceNear(t.X, t.Z, c.Y) is { } sy && MathF.Abs(sy - c.Y) < 80 ? t with { Y = sy } : t with { Y = c.Y };
            var info = ((RE5Editor.Core.Xfs.XfsObject)list[i]!).Children("mpInfo").First();
            info.SetVector3("mPosition", t);
            Console.WriteLine($"  #{i} {((RE5Editor.Core.Xfs.XfsObject)list[i]!).GetString("mUnitClass")} at {t}");
        }
        var res = new LayoutResource
        {
            Entry = new RE5Editor.Core.Arc.ArcEntry { Path = $@"stage\{stageId}\soft\{newName}", TypeHash = te.TypeHash, CompressedSize = 0, DecompressedSize = 0, Flags = 2, Offset = 0, Index = -1 },
            Document = xd, OriginalBytes = [], IsNew = true,
        };
        doc.AddNewLayout(res);
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>Which entries of an archive contain any of the given ASCII strings (case-insensitive), and how often.</summary>
    static int ArcGrep(string arcPath, string[] needles)
    {
        var arc = RE5Editor.Core.Arc.ArcArchive.Open(arcPath);
        foreach (var e in arc.Entries)
        {
            var text = System.Text.Encoding.Latin1.GetString(arc.Extract(e));
            foreach (var n in needles)
            {
                int c = 0, i = 0;
                while ((i = text.IndexOf(n, i, StringComparison.OrdinalIgnoreCase)) >= 0) { c++; i += n.Length; }
                if (c > 0) Console.WriteLine($"{e.Path} 0x{e.TypeHash:X8}: '{n}' x{c}");
            }
        }
        return 0;
    }

    /// <summary>
    /// Experiment: records of one kind in a file of another kind the map already loads (e.g. items in a prop file, for a map
    /// with no item file). Every record of <paramref name="srcEntry"/> is copied into <paramref name="targetFile"/> (outer
    /// record from its first record, set-info from the source) and placed in a ring around start 1.
    /// </summary>
    static int CrossKindTest(string arcPath, string stageId, string outRoot, string srcArc, string srcEntry, string targetFile)
    {
        GuardOutput(outRoot);
        var doc = StageDocument.Open(arcPath, stageId);
        var c = doc.PlayerStarts?.Starts.FirstOrDefault()?.Position ?? throw new InvalidOperationException("CoreResource.arc not found next to the stage archive.");
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var donor = doc.Entities.First(e => e.SourceEntry.EndsWith("\\" + targetFile, StringComparison.OrdinalIgnoreCase));
        var ta = RE5Editor.Core.Arc.ArcArchive.Open(srcArc);
        var xd = RE5Editor.Core.Xfs.XfsDocument.Parse(ta.Extract(ta.Entries.First(x => x.Path.Equals(srcEntry, StringComparison.OrdinalIgnoreCase))));
        var recs = xd.Root.Require("mSetInfos").Values.OfType<RE5Editor.Core.Xfs.XfsObject>().ToList();
        for (int i = 0; i < recs.Count; i++)
        {
            double a = 2 * Math.PI * i / recs.Count;
            var t = c + new System.Numerics.Vector3((float)(250 * Math.Cos(a)), 0, (float)(250 * Math.Sin(a)));
            for (int k = 0; k < 12 && nav is not null && !nav.IsOnMesh(t); k++) t = c + (t - c) * 0.85f;
            t = nav?.SurfaceNear(t.X, t.Z, c.Y) is { } sy && MathF.Abs(sy - c.Y) < 80 ? t with { Y = sy } : t with { Y = c.Y };
            var r = recs[i];
            var e = doc.ImportWithTables(donor, r.GetString("mUnitClass")!, r.GetString("mInfoClass")!, r.Children("mpInfo").First());
            e.Position = t;
            Console.WriteLine($"  {e.Id} {e.UnitClass} ({e.InfoClass}) at {t}");
        }
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>Story maps: what can be added of each kind (enemy, item, prop) and how the map's own records of that kind come in (file loaded at start, or a script).</summary>
    static int StoryKinds(string[] arcs)
    {
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(Path.GetDirectoryName(Path.GetFullPath(arcs[0]))!);
        string game = Environment.GetEnvironmentVariable("RE5_ARCHIVE_DIR") ?? Path.GetDirectoryName(Path.GetFullPath(arcs[0]))!;
        lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(game);
        var types = new Dictionary<int, int>();
        foreach (var arc in arcs)
        {
            string id = Path.GetFileNameWithoutExtension(arc);
            StageDocument doc;
            try { doc = StageDocument.Open(arc, id); } catch (Exception ex) { Console.WriteLine($"## {id}: {ex.Message}"); continue; }
            if (!doc.Variants.Contains("(root)")) continue;
            doc.ExternalTemplate = lib.Find; doc.StoryScriptTemplate = lib.StoryScript; doc.StoryLayoutTemplate = lib.StoryLayout; doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
            foreach (var r in doc.SpawnReferences) types[r.Type] = types.GetValueOrDefault(r.Type) + 1;
            var root = doc.Entities.Where(e => e.Variant == "(root)").ToList();
            string Files(EntityKind k) => string.Join(" ", root.Where(e => e.Kind == k).GroupBy(e => e.SourceEntry[(e.SourceEntry.LastIndexOf('\\') + 1)..]).Select(g => $"{g.Key}x{g.Count()}"));
            var items = RE5Editor.Core.Analysis.ItemCatalog.UnitClasses(game).Count(u => RE5Editor.Core.Analysis.AddItemCommand.CanAdd(doc, "(root)", u));
            var props = RE5Editor.Core.Analysis.PropCatalog.UnitClasses(doc).Count(u => RE5Editor.Core.Analysis.AddPropCommand.CanAdd(doc, "(root)", u));
            var ems = RE5Editor.Core.Analysis.EnemyCatalog.UnitClasses(game).Count(u => RE5Editor.Core.Editing.AddEnemyCommand.CanAdd(doc, "(root)", u));
            Console.WriteLine($"## {id}: boxes start enemies {doc.StartsEnemiesFromBoxes}; can add enemies {ems}, items {items}, props {props}");
            Console.WriteLine($"   items: {Files(EntityKind.Item)}");
            Console.WriteLine($"   props: {Files(EntityKind.Object)}");
            Console.WriteLine($"   other: {Files(EntityKind.Other)}");
            var refd = doc.SpawnReferences.Where(r => r.Type != 2).GroupBy(r => r.Type).Select(g => $"type {g.Key}: {g.Count()} ({string.Join(",", g.Select(r => r.No0).Distinct().Take(8))})");
            Console.WriteLine($"   script refs other than enemies: {string.Join("; ", refd)}");
        }
        Console.WriteLine("ref types: " + string.Join(", ", types.OrderBy(k => k.Key).Select(k => $"{k.Key}:{k.Value}")));
        return 0;
    }

    /// <summary>In-game test M17: props (types from any map, through the Prop Catalogue command) in a ring around player start 1; "unit*N" = a row of N.</summary>
    static int PropAddTest(string arcPath, string stageId, string outRoot, string[] specs, string variant)
    {
        GuardOutput(outRoot);
        var doc = StageDocument.Open(arcPath, stageId);
        var tl = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(Path.GetDirectoryName(Path.GetFullPath(arcPath))!);
        var game = Environment.GetEnvironmentVariable("RE5_ARCHIVE_DIR");
        if (game is not null) tl = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(game);
        doc.ExternalTemplate = tl.Find;
        doc.StoryScriptTemplate = tl.StoryScript;
        doc.StoryLayoutTemplate = tl.StoryLayout;
        doc.StoryAreaScriptTemplate = tl.StoryAreaScript;
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var c = doc.PlayerStarts?.Starts.FirstOrDefault()?.Position ?? throw new InvalidOperationException("CoreResource.arc not found next to the stage archive.");
        System.Numerics.Vector3 Ground(System.Numerics.Vector3 t)
        {
            for (int k = 0; k < 12 && nav is not null && !nav.IsOnMesh(t); k++) t = c + (t - c) * 0.85f;
            return nav?.SurfaceNear(t.X, t.Z, c.Y) is { } sy && MathF.Abs(sy - c.Y) < 80 ? t with { Y = sy } : t with { Y = c.Y };
        }
        for (int i = 0; i < specs.Length; i++)
        {
            var parts = specs[i].Split('*');
            int n = parts.Length > 1 ? int.Parse(parts[1]) : 1;
            double a = 2 * Math.PI * i / specs.Length;
            var dir = new System.Numerics.Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
            var side = new System.Numerics.Vector3(-dir.Z, 0, dir.X);
            for (int j = 0; j < n; j++)
            {
                var t = Ground(c + dir * 450 + side * (j - (n - 1) / 2f) * 110);
                var cmd = RE5Editor.Core.Analysis.AddPropCommand.Create(doc, variant, parts[0], t);
                cmd.Do();
                var e = cmd.Created!;
                Console.WriteLine($"  {e.Id,-40} {e.UnitClass,-18} {RE5Editor.Core.Analysis.PropCatalog.NameOf(e.UnitClass),-24} {t}{(cmd.FromOtherStage ? "  (from another map)" : "")}");
            }
        }
        foreach (var l in tl.Log) Console.WriteLine("  template " + l);
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    static int ClusterTest(string arcPath, string stageId, string outRoot, string variant)
    {
        GuardOutput(outRoot);
        var doc = StageDocument.Open(arcPath, stageId);
        var meshes = doc.LoadGeometry();
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var anchor = doc.Entities.Single(e => e.Id == $@"stage\{stageId}\soft\{variant}\{stageId}_em00#0");
        var movers = doc.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Enemy && e.SpawnsAtStart
                                             && e != anchor && e.UnitClass != "uEm62").ToList();
        Console.WriteLine($"anchor {anchor.DisplayName} at {anchor.Position}; moving {movers.Count} enemies");
        for (int i = 0; i < movers.Count; i++)
        {
            double a = 2 * Math.PI * i / movers.Count;
            var t = anchor.Position + new System.Numerics.Vector3((float)(300 * Math.Cos(a)), 0, (float)(300 * Math.Sin(a)));
            if (GroundBelow(meshes, t) is { } gy) t.Y = gy;
            // Keep the ring on walkable ground (M12: three enemies placed over a drop fell and died).
            if (nav is not null && !nav.IsOnMesh(t))
            {
                var fix = Enumerable.Range(1, 12).Select(k => anchor.Position + (t - anchor.Position) * (1 - k / 13f))
                                    .FirstOrDefault(p => nav.IsOnMesh(p), anchor.Position);
                if (nav.SurfaceNear(fix.X, fix.Z, fix.Y) is { } sy) fix.Y = sy;
                t = fix;
            }
            Console.WriteLine($"  {movers[i].DisplayName,-28} {movers[i].Position} -> {t}  on navmesh: {nav?.IsOnMesh(t)}");
            movers[i].Position = t;
        }
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>For every item record, compares mItemSet[*].Pos/Ang with the record's mPosition/mAngle.</summary>
    static int ItemAudit(string[] arcPaths)
    {
        foreach (var path in arcPaths)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            var doc = StageDocument.Open(path, id);
            int items = 0, sets = 0, posEq = 0, angEq = 0, multi = 0;
            var units = new Dictionary<string, HashSet<long>>();
            foreach (var e in doc.Entities.Where(e => e.Kind == EntityKind.Item))
            {
                items++;
                var list = e.Info.Children("mItemSet").ToList();
                if (list.Count > 1) multi++;
                foreach (var s in list)
                {
                    sets++;
                    if (s.GetVector3("Pos") == e.Position) posEq++;
                    if (s.GetVector3("Ang") == e.Angle) angEq++;
                    if (s.GetInteger("ItemId") is { } iid)
                        (units.TryGetValue(e.UnitClass, out var h) ? h : units[e.UnitClass] = []).Add(iid);
                }
            }
            Console.WriteLine($"{id}: items {items}, itemsets {sets}, Pos==mPosition {posEq}, Ang==mAngle {angEq}, records with >1 set {multi}");
            Console.WriteLine("  " + string.Join(" ", units.OrderBy(k => k.Key).Select(k => $"{k.Key}={string.Join("/", k.Value.Order())}")));
        }
        return 0;
    }

    /// <summary>
    /// In-game test M3 for s400 merce: em00 #0 -> uEm21; four copies of em00 #0 around the barrels;
    /// em00 #1 (rooftop) removed from spawn tables; the first placed hand grenade (uWp06) moved next to the barrels.
    /// </summary>
    static int EncounterTest(string arcPath, string stageId, string outRoot, bool hp)
    {
        GuardOutput(outRoot);
        var doc = StageDocument.Open(arcPath, stageId);
        var meshes = doc.LoadGeometry();
        string em00 = $@"stage\{stageId}\soft\merce\{stageId}_em00";
        var anchor = doc.Entities.Single(e => e.Id == em00 + "#0");
        var roof = doc.Entities.Single(e => e.Id == em00 + "#1");
        var stack = new CommandStack();
        var dup = new DuplicateEntitiesCommand(doc, [anchor, anchor, anchor, anchor], System.Numerics.Vector3.Zero);
        stack.Execute(dup);
        for (int i = 0; i < dup.Created.Count; i++)
        {
            double a = 2 * Math.PI * i / dup.Created.Count;
            var t = anchor.Position + new System.Numerics.Vector3((float)(250 * Math.Cos(a)), 0, (float)(250 * Math.Sin(a)));
            if (GroundBelow(meshes, t) is { } gy) t.Y = gy;
            dup.Created[i].Position = t;
        }
        stack.Execute(new SetUnitClassCommand(doc, [anchor], "uEm21"));
        stack.Execute(new DisableSpawnsCommand(doc, [roof]));
        if (hp)
        {
            // M4: the converted megaphone majini gets 20000 health, the four copies 1 health.
            stack.Execute(new SetFieldCommand([anchor], "mLife", "20000"));
            stack.Execute(new SetFieldCommand(dup.Created, "mLife", "1"));
        }
        var egg = doc.Entities.First(e => e.Variant == "merce" && e.Kind == EntityKind.Item && e.UnitClass == "uWp06" && e.Position != System.Numerics.Vector3.Zero);
        var eggPos = anchor.Position + new System.Numerics.Vector3(0, 0, -150);
        if (GroundBelow(meshes, eggPos) is { } ey) eggPos.Y = ey;
        Console.WriteLine($"egg {egg.DisplayName} {egg.Position} -> {eggPos}");
        egg.Position = eggPos;
        foreach (var c in stack.History) Console.WriteLine($"  {c.Description}");
        foreach (var d in RE5Editor.Core.Validation.Validator.Run(doc, null)) Console.WriteLine($"  [{d.Severity}] {d.Code} {d.Message}");
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>Parses every rTexture in the given archives and summarises formats and failures.</summary>
    /// <summary>Loads the display model of every enemy unit class placed in the given stage archives.</summary>
    /// <summary>Lists every FSM parameter object that carries mKeepEmNum (enemy-add groups) with all its scalar fields.</summary>
    /// <summary>
    /// For each stage archive: moves one merce enemy by +10 X, raises one merce spawn group's max-at-once by 1,
    /// builds with full verification into outDir (never the game folder) and reports the result.
    /// </summary>
    /// <summary>In-game test M5: sets max-enemies-at-once on every merce spawn group, builds and verifies.</summary>
    /// <summary>Per layout file: kinds and unit classes; per FSM: spawn-record types and what they point at.</summary>
    static int PlacementAudit(string arcPath, string variant)
    {
        string id = Path.GetFileNameWithoutExtension(arcPath);
        var st = StageDocument.Open(arcPath, id);
        foreach (var g in st.Entities.Where(e => e.Variant == variant).GroupBy(e => e.SourceEntry))
            Console.WriteLine($"{g.Key}: {g.Count()} [{string.Join(" ", g.GroupBy(e => $"{e.Kind}/{e.InfoClass}").Select(k => $"{k.Key}x{k.Count()}"))}] " +
                              string.Join(" ", g.GroupBy(e => e.UnitClass).Select(k => $"{k.Key}x{k.Count()}")));
        foreach (var g in st.SpawnReferences.Where(r => r.Fsm.Entry.Path.Contains($@"\{variant}\")).GroupBy(r => (r.FsmName, r.Type)))
            Console.WriteLine($"FSM {g.Key.FsmName} type {g.Key.Type}: {g.Count()} refs, No0 values {string.Join(",", g.Select(r => r.No0).Distinct().Order())}");
        return 0;
    }

    /// <summary>
    /// In-game test M6 (s400 merce): every time bonus object (uOm0100) and every uIt0608/uIt0301 item is copied
    /// 1 m (+100 X) from the original; time bonus copies are set to 90 seconds. Builds and verifies.
    /// </summary>
    /// <summary>Parses every rCollision / rNavigationMesh in the given archives and prints counts and bounds.</summary>
    /// <summary>How many original placements (per kind) sit on the navigation mesh, per map.</summary>
    /// <summary>
    /// For each unit archive: skeleton sanity (bind pose skin matrices ≈ identity, bone indices in range) and LMT motion
    /// statistics (buffer types per usage; norms of decoded first-frame rotations, which must be ≈ 1 if the codec is right).
    /// </summary>
    /// <summary>Builds a test archive with the activation areas of the given FSMs (comma-separated) shrunk to a 200 × 200 box at its far corner.</summary>
    static int AreaTest(string arcPath, string outDir, string variant, string fsm)
    {
        var st = StageDocument.Open(arcPath, Path.GetFileNameWithoutExtension(arcPath));
        var areas = st.TriggerAreas.Where(a => a.Variant == variant && a.TaskType == TriggerArea.TaskStartFsm && a.Fsms.Any(f => fsm.Split(',').Contains(f))).ToList();
        if (areas.Count == 0) { Console.Error.WriteLine($"No area starts {fsm}"); return 1; }
        foreach (var a in areas)
        {
            Console.WriteLine($"{a.Id}: centre {a.Center} size {a.Size} floor {a.FloorY} height {a.Height}");
            new SetAreaBoxCommand(a, a.Max - new System.Numerics.Vector2(100, 100), new(200, 200), a.FloorY, a.Height).Do();
            Console.WriteLine($"  -> centre {a.Center} size {a.Size}");
        }
        var r = RE5Editor.Core.Build.ModBuilder.Build(st, outDir, _ => false);
        Console.WriteLine(r.Report);
        return r.Success ? 0 : 1;
    }

    /// <summary>Sets the kill thresholds of one FSM (in file order, comma-separated) and builds a verified archive.</summary>
    static int KillTest(string arcPath, string outDir, string fsmName, string values)
    {
        var st = StageDocument.Open(arcPath, Path.GetFileNameWithoutExtension(arcPath));
        var ks = st.KillTriggers.Where(k => k.Variant == "merce" && k.FsmName == fsmName).ToList();
        var vs = values.Split(',').Select(int.Parse).ToList();
        for (int i = 0; i < Math.Min(ks.Count, vs.Count); i++)
        {
            Console.WriteLine($"{ks[i].Label} -> {vs[i]}");
            new SetKillThresholdCommand(ks[i], vs[i]).Do();
        }
        var r = RE5Editor.Core.Build.ModBuilder.Build(st, outDir, _ => false);
        Console.WriteLine(r.Report);
        return r.Success ? 0 : 1;
    }

    /// <summary>Seeded remix (options: swap=0.5 move=800 boss=0.3 bosses) and a verified build.</summary>
    static int RemixTest(string arcPath, string outDir, int seed, string[] opts)
    {
        var st = StageDocument.Open(arcPath, Path.GetFileNameWithoutExtension(arcPath));
        string? Opt(string k) => opts.FirstOrDefault(o => o.StartsWith(k + "="))?[(k.Length + 1)..];
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var gen = new EncounterGenerator
        {
            Seed = seed, Variant = Opt("variant") ?? "merce", SwapChance = double.Parse(Opt("swap") ?? "0.5", ci), MoveRadius = float.Parse(Opt("move") ?? "0", ci),
            BossTimingSpread = double.Parse(Opt("boss") ?? "0", ci), IncludeBosses = opts.Contains("bosses"),
            ExtraEnemies = double.Parse(Opt("extra") ?? "0", ci), BossesAtStart = int.Parse(Opt("startbosses") ?? "0", ci),
            MaxAtOnceFactor = double.Parse(Opt("keep") ?? "1", ci),
        };
        var nav = OverlayMesh.FromArchive(st.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var r = gen.Create(st, nav);
        foreach (var l in r.Log) Console.WriteLine(l);
        r.Command?.Do();
        foreach (var g in st.Entities.Where(e => e.Variant == "merce" && e.Kind == EntityKind.Enemy).GroupBy(e => e.UnitClass).OrderBy(g => g.Key))
            Console.WriteLine($"  {g.Key}: {g.Count()}");
        var b = RE5Editor.Core.Build.ModBuilder.Build(st, outDir, _ => false);
        foreach (var l in b.Report.Split((char)10).Where(l => l.Contains("verified") || l.Contains("VERIFIED") || l.Contains("FAILED") || l.Contains("SHA")))
            Console.WriteLine(l.TrimEnd());
        return b.Success ? 0 : 1;
    }

    /// <summary>Lists the per-stage position sets (class 0x671F21DA, "stage\sNNN\soft\sNNN") in CoreResource.arc.</summary>
    static int StartScan(string coreArc)
    {
        var arc = ArcArchive.Open(coreArc);
        foreach (var e in arc.Entries.Where(x => x.TypeHash == 0x671F21DA).OrderBy(x => x.Path, StringComparer.Ordinal))
        {
            var doc = XfsDocument.Parse(arc.Extract(e));
            var pts = doc.Root.Descendants().Where(o => o.Field("Pos") is not null).ToList();
            Console.WriteLine($"{e.Path}: {pts.Count} entries");
            for (int i = 0; i < pts.Count; i++)
            {
                var b = (byte[])pts[i].Field("Pos")!.Values[0]!;
                var o = (byte[])pts[i].Field("OfsPos")!.Values[0]!;
                Console.WriteLine($"  #{i} pos ({BitConverter.ToSingle(b, 0):0.#}, {BitConverter.ToSingle(b, 4):0.#}, {BitConverter.ToSingle(b, 8):0.#}) ang {pts[i].GetFloat("Ang"):0.###} partner offset ({BitConverter.ToSingle(o, 0):0.#}, {BitConverter.ToSingle(o, 8):0.#})");
            }
        }
        return 0;
    }

    /// <summary>Test build: every entry of one stage's position set moved to (x, y, z); writes a verified CoreResource.arc.</summary>
    static int StartTest(string coreArc, string outRoot, string stage, float x, float y, float z)
    {
        GuardOutput(outRoot);
        byte[] original = File.ReadAllBytes(coreArc);
        var arc = ArcArchive.Parse(original);
        string path = $@"stage\{stage}\soft\{stage}";
        var entry = arc.Entries.Single(e => e.TypeHash == 0x671F21DA && e.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
        byte[] before = arc.Extract(entry);
        var doc = XfsDocument.Parse(before);
        if (!doc.Serialize().AsSpan().SequenceEqual(before)) { Console.WriteLine("XFS does not round-trip byte-identically; refusing."); return 5; }
        int n = 0;
        // START_INDEX=k moves only entry k (0-based); default: all entries.
        int? only = int.TryParse(Environment.GetEnvironmentVariable("START_INDEX"), out var oi) ? oi : null;
        foreach (var (o, idx) in doc.Root.Descendants().Where(o => o.Field("Pos") is not null).Select((o, i) => (o, i)))
        {
            if (only is { } k && idx != k) continue;
            var f = o.Field("Pos")!;
            var b = ((byte[])f.Values[0]!).ToArray();
            BitConverter.GetBytes(x).CopyTo(b, 0); BitConverter.GetBytes(y).CopyTo(b, 4); BitConverter.GetBytes(z).CopyTo(b, 8);
            f.Values[0] = b; n++;
        }
        byte[] after = doc.Serialize();
        var list = arc.Entries.Select(e => e == entry ? ArcWriteEntry.Replace(e, after) : ArcWriteEntry.Preserve(arc, e)).ToList();
        string outPath = Path.Combine(outRoot, "nativePC_MT", "Image", "Archive", "CoreResource.arc");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        ArcWriter.WriteAtomic(outPath, ArcWriter.Build(list));
        var report = ArcIntegrity.Compare(original, File.ReadAllBytes(outPath));
        Console.Write(report.ToText());
        var check = XfsDocument.Parse(ArcArchive.Open(outPath).Extract(ArcArchive.Open(outPath).Entries.Single(e => e.Path == entry.Path && e.TypeHash == entry.TypeHash)));
        bool moved = check.Root.Descendants().Where(o => o.Field("Pos") is not null).Select((o, i) => (o, i))
            .All(p => (only is { } k && p.i != k) || BitConverter.ToSingle((byte[])p.o.Field("Pos")!.Values[0]!, 0) == x);
        bool ok = report.OnlyExpectedChanges(new HashSet<string> { entry.Key }) && moved;
        Console.WriteLine($"{n} entries moved to ({x}, {y}, {z}); {(ok ? "BUILD VERIFIED" : "VERIFICATION FAILED")}");
        Console.WriteLine($"Output: {outPath}");
        return ok ? 0 : 6;
    }

    static int ModConflictCheck(string original, string[] mods)
    {
        var r = RE5Editor.Core.Analysis.ModConflicts.Compare(ArcArchive.Open(original), mods.Select(m => (m, m)), []);
        Console.Write(RE5Editor.Core.Analysis.ModConflicts.Format(r));
        return r.Conflicts.Count == 0 ? 0 : 2;
    }

    static int FsmGraphDump(string arcPath, string variant)
    {
        var st = StageDocument.Open(arcPath, Path.GetFileNameWithoutExtension(arcPath));
        foreach (var fsm in st.Fsms.Where(f => f.Entry.Path.Contains($@"\{variant}\", StringComparison.OrdinalIgnoreCase)))
        {
            var g = FsmGraph.Build(fsm, st.KillTriggers);
            Console.WriteLine($"== {g.Name}");
            foreach (var s in g.States)
                Console.WriteLine($"  [{s.X},{s.Y}]{(s.IsInitial ? " *" : "")} {s.Name}: {string.Join(", ", s.Actions.Select(a => a.Name))}");
            foreach (var t in g.Transitions)
                Console.WriteLine($"    {t.From} -> {t.To} when {t.Condition}{(t.Kill is null ? "" : " [editable]")}");
        }
        return 0;
    }

    static int KillScan(string[] arcs)
    {
        foreach (var a in arcs)
        {
            var st = StageDocument.Open(a, Path.GetFileNameWithoutExtension(a));
            foreach (var k in st.KillTriggers.Where(k => k.Variant == "merce"))
            {
                var who = st.SpawnedBy(k).GroupBy(e => e.UnitClass).Select(g => $"{g.Count()}x {g.Key}");
                Console.WriteLine($"{st.StageId} {k.Label} (from {k.FromState}): {string.Join(", ", who)}");
            }
        }
        return 0;
    }

    static int TriggerScan(string[] arcs)
    {
        foreach (var a in arcs)
        {
            var list = TriggerAreas.FromArchive(ArcArchive.Open(a));
            Console.WriteLine($"{Path.GetFileName(a)}: {list.Count} areas");
            foreach (var g in list.Where(t => t.Variant == "merce").GroupBy(t => (t.Table, t.TaskType)))
                Console.WriteLine($"  {g.Key.Table} task {g.Key.TaskType}: {g.Count()}  {string.Join(" | ", g.Select(t => t.Fsms.Count > 0 ? string.Join("+", t.Fsms) : "-").Distinct().Take(6))}");
            var st = StageDocument.Open(a, Path.GetFileNameWithoutExtension(a));
            foreach (var g in st.SpawnGroups.Where(g => g.Variant == "merce"))
            {
                var areas = st.AreasFor(g).ToList();
                var stock = st.StockEntities(g).ToList();
                int inside = stock.Count(e => areas.Any(ar => ar.Contains(e.Position)));
                Console.WriteLine($"    {g.DisplayName}: {areas.Count} area(s), {inside}/{stock.Count} stock enemies inside");
            }
        }
        return 0;
    }

    static int Summary(string arcPath, string variant)
    {
        var st = StageDocument.Open(arcPath, Path.GetFileNameWithoutExtension(arcPath));
        Console.WriteLine(RE5Editor.Core.Analysis.EncounterSummary.Build(st, variant, TriggerAreas.FromArchive(st.Archive)));
        return 0;
    }

    static int PoseScan(string[] arcPaths)
    {
        foreach (var path in arcPaths)
        {
            var arc = RE5Editor.Core.Arc.ArcArchive.Open(path);
            string code = Path.GetFileNameWithoutExtension(path)[1..].ToLowerInvariant();
            var me = arc.Entries.Where(e => e.TypeName == "rModel" && e.Path.Contains(@"\model\") && !e.Path.EndsWith("_low")).FirstOrDefault(e => Path.GetFileName(e.Path).StartsWith(code[..2] + code[2..], StringComparison.OrdinalIgnoreCase))
                     ?? arc.Entries.FirstOrDefault(e => e.TypeName == "rModel" && e.Path.Contains(@"pawn\"));
            if (me is null) { Console.WriteLine($"{code}: no model"); continue; }
            var g = Mod156.Read(me.Path, arc.Extract(me), out _);
            if (g.Skeleton is not { } sk) { Console.WriteLine($"{code}: {me.Path} has no skeleton"); continue; }
            var m = sk.SkinMatrices(null);
            float err = m.Max(x => MathF.Abs(x.M11 - 1) + MathF.Abs(x.M22 - 1) + MathF.Abs(x.M33 - 1) + MathF.Abs(x.M12) + MathF.Abs(x.M13) + MathF.Abs(x.M21) + MathF.Abs(x.M41) + MathF.Abs(x.M42) + MathF.Abs(x.M43));
            int badBone = g.SkinBones.Count(b => b >= sk.Bones.Length);
            float wsum = g.Positions.Length == 0 ? 0 : Enumerable.Range(0, g.Positions.Length).Average(v => g.SkinWeights.Skip(v * 4).Take(4).Sum());
            Console.WriteLine($"{code}: {me.Path} bones {sk.Bones.Length}, bind error {err:G3}, out-of-range bone refs {badBone}, mean weight sum {wsum:F3}");
            foreach (var le in arc.Entries.Where(e => e.TypeHash == 0x76820D81).Take(2))
            {
                var bytes = arc.Extract(le);
                var lmt = LmtFile.Parse(bytes);
                var used = lmt.Motions.Where(x => x is not null).ToList();
                var hist = used.SelectMany(x => x!.Tracks).GroupBy(t => (t.Usage, t.BufferType)).OrderBy(x => x.Key).Select(x => $"u{x.Key.Usage}/b{x.Key.BufferType}x{x.Count()}");
                var norms = used.SelectMany(x => x!.Tracks.Where(t => t.Usage == 0 && t.DataLength > 0).Select(t => LmtFile.DecodeRotation(bytes, t))).Where(q => q is not null).Select(q => q!.Value.Length()).ToList();
                Console.WriteLine($"  {le.Path}: {used.Count}/{lmt.Motions.Count} motions; {string.Join(" ", hist)}");
                if (norms.Count > 0) Console.WriteLine($"    decoded rotations {norms.Count}: |q| min {norms.Min():F3} mean {norms.Average():F3} max {norms.Max():F3}");
                var ids = sk.Bones.Select(b => b.AnimId).ToHashSet();
                int matched = used.First()!.Tracks.Count(t => t.Usage == 0 && ids.Contains(t.AnimId));
                Console.WriteLine($"    motion {used.First()!.Index}: {used.First()!.FrameCount} frames, rotation tracks matching bones {matched}/{used.First()!.Tracks.Count(t => t.Usage == 0)}");
            }
        }
        return 0;
    }

    static int NavAudit(string[] arcPaths)
    {
        foreach (var path in arcPaths)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            var st = StageDocument.Open(path, id);
            var nav = OverlayMesh.FromArchive(st.Archive).FirstOrDefault(m => m.Kind == OverlayKind.Navigation);
            if (nav is null) { Console.WriteLine($"{id}: no navmesh"); continue; }
            var q = new NavMeshQuery(nav);
            foreach (var g in st.Entities.GroupBy(e => (e.Variant, e.Kind)))
            {
                var off = g.Where(e => !q.IsOnMesh(e.Position)).ToList();
                if (Environment.GetEnvironmentVariable("NAV_DETAIL") is { } det)
                    foreach (var e in g.Where(e => e.GroupName.EndsWith(det)))
                        Console.WriteLine($"   {e.DisplayName} {e.Position} on={q.IsOnMesh(e.Position)} surface={q.SurfaceNear(e.Position.X, e.Position.Z, e.Position.Y)?.ToString("F0") ?? "none"}");
                Console.WriteLine($"{id} {g.Key,-7} {g.Count() - off.Count}/{g.Count()} on navmesh" +
                    (off.Count > 0 ? "; off: " + string.Join(", ", off.Take(6).Select(e => $"{e.UnitClass}#{e.RecordIndex} dY {(q.SurfaceNear(e.Position.X, e.Position.Z, e.Position.Y) is { } h ? (e.Position.Y - h).ToString("F0") : "none")}")) : ""));
            }
        }
        return 0;
    }

    static int OverlayScan(string[] arcPaths)
    {
        int bad = 0;
        foreach (var path in arcPaths)
        {
            var arc = RE5Editor.Core.Arc.ArcArchive.Open(path);
            int expected = arc.Entries.Count(e => e.TypeName is "rCollision" or "rNavigationMesh");
            var meshes = OverlayMesh.FromArchive(arc, m => { Console.WriteLine("  FAIL " + m); bad++; }).ToList();
            foreach (var m in meshes)
            {
                var lo = m.Vertices.Aggregate(new System.Numerics.Vector3(float.MaxValue), System.Numerics.Vector3.Min);
                var hi = m.Vertices.Aggregate(new System.Numerics.Vector3(float.MinValue), System.Numerics.Vector3.Max);
                var attrs = string.Join(",", m.FaceAttributes.GroupBy(a => a).OrderByDescending(g => g.Count()).Take(5).Select(g => $"{g.Key:X}x{g.Count()}"));
                Console.WriteLine($"{Path.GetFileName(path)} {m.Kind,-10} {m.EntryPath}: {m.Vertices.Length} verts, {m.TriangleCount} tris, bounds {lo:F0}..{hi:F0}, attrs {attrs}");
            }
            if (meshes.Count != expected) bad++;
        }
        return bad == 0 ? 0 : 1;
    }

    static int ItemTest(string arcPath, string outDir)
    {
        string id = Path.GetFileNameWithoutExtension(arcPath);
        var st = StageDocument.Open(arcPath, id);
        var bonus = st.Entities.Where(e => e.Variant == "merce" && e.UnitClass == "uOm0100").ToList();
        var items = st.Entities.Where(e => e.Variant == "merce" && e.UnitClass is "uIt0608" or "uIt0301").ToList();
        var dup = new DuplicateEntitiesCommand(st, [.. bonus, .. items], new System.Numerics.Vector3(100, 0, 0));
        dup.Do();
        var copies = dup.Created.Where(e => e.UnitClass == "uOm0100").ToList();
        new SetFieldCommand(copies, "mLife", "90").Do();
        foreach (var e in dup.Created)
            Console.WriteLine($"{e.UnitClass} {e.Id} at ({e.Position.X:F0}, {e.Position.Y:F0}, {e.Position.Z:F0}) copy of {e.DuplicatedFrom}" +
                              (e.UnitClass == "uOm0100" ? $", original {Life(st.Entities.First(x => x.Id == e.DuplicatedFrom))} s, copy {Life(e)} s" : ""));
        var r = RE5Editor.Core.Build.ModBuilder.Build(st, outDir, p => p.Contains("steamapps", StringComparison.OrdinalIgnoreCase));
        Console.WriteLine(r.Report);
        return r.Success ? 0 : 1;
    }

    static int Life(PlacedEntity e) => BitConverter.ToInt32((byte[])e.Info.Require("mLife").Values[0]!);

    static int SpawnTest(string arcPath, string outDir, string keep)
    {
        string id = Path.GetFileNameWithoutExtension(arcPath);
        var st = StageDocument.Open(arcPath, id);
        var groups = st.SpawnGroups.Where(g => g.Variant == "merce").ToList();
        foreach (var g in groups) Console.WriteLine($"{g.DisplayName}: max {g.Get("mKeepEmNum")} -> {keep}, stock {g.Stock.Count}");
        new SetGroupFieldCommand(groups, "mKeepEmNum", keep).Do();
        var r = RE5Editor.Core.Build.ModBuilder.Build(st, outDir, p => p.Contains("steamapps", StringComparison.OrdinalIgnoreCase));
        Console.WriteLine(r.Report);
        return r.Success ? 0 : 1;
    }

    /// <summary>Every enemy archive in the folder: model, number of skins, triangles per skin (min..max), empty skins.</summary>
    static int SkinScan(string archiveDir)
    {
        var lib = new UnitModelLibrary(archiveDir);
        int bad = 0;
        foreach (var f in Directory.GetFiles(archiveDir, "uEm*.arc").Order())
        {
            string unit = Path.GetFileNameWithoutExtension(f);
            var m = lib.GetForCatalog(unit);
            if (m is null) { Console.WriteLine($"{unit,-22} no character model"); continue; }
            var usable = m.Montage?.UsableSkins.Select(k => k.Index).ToList() ?? [];
            var tris = usable.Select(k => m.ForSkin(k).Triangles.Length / 3).ToList();
            int empty = tris.Count(t => t == 0); bad += empty;
            Console.WriteLine($"{unit,-22} {m.ModelPath,-30}{(m.ModelGuessed ? "?" : " ")} skins {usable.Count,3}/{m.SkinCount,-3} tris {(tris.Count > 0 ? $"{tris.Min():N0}..{tris.Max():N0}" : $"{m.Geometry.Triangles.Length / 3:N0}")}{(empty > 0 ? $"  EMPTY {empty}" : "")}");
        }
        foreach (var l in lib.Log) Console.WriteLine("  " + l);
        return bad == 0 ? 0 : 1;
    }

    /// <summary>Research: model mesh groups and the MTG (type 0x4E2FEF36) records of each unit archive.</summary>
    static int MontageScan(string[] arcPaths)
    {
        foreach (var path in arcPaths)
        {
            var arc = ArcArchive.Open(path);
            Console.WriteLine($"=== {Path.GetFileName(path)}");
            foreach (var m in arc.Entries.Where(e => e.TypeHash == ResourceTypes.Model && e.Path.StartsWith(@"pawn\") && !e.Path.EndsWith("_low")))
            {
                var groups = RE5Editor.Core.Stage.Mod156.MeshGroups(arc.Extract(m));
                Console.WriteLine($"{m.Path}: groups " + string.Join(" ", groups.GroupBy(g => g.Group).OrderBy(g => g.Key).Select(g => $"{g.Key}({g.First().BaseMap})")));
            }
            foreach (var e in arc.Entries.Where(e => e.TypeHash == 0x4E2FEF36))
            {
                byte[] d = arc.Extract(e);
                uint ver = BitConverter.ToUInt32(d, 4), a = BitConverter.ToUInt32(d, 8), n = BitConverter.ToUInt32(d, 12), c = BitConverter.ToUInt32(d, 16), off = BitConverter.ToUInt32(d, 20);
                Console.WriteLine($"{e.Path} MTG v{ver} a={a} n={n} c={c} off=0x{off:X} len={d.Length} recsize={(d.Length - off) / Math.Max(1, n):F1}");
                var heads = new List<string>();
                for (int i = 0; i < a && 24 + i * 8 + 8 <= off; i++)
                    heads.Add($"{BitConverter.ToUInt16(d, 24 + i * 8)}/{BitConverter.ToUInt16(d, 26 + i * 8)}/{BitConverter.ToUInt32(d, 28 + i * 8):X}");
                Console.WriteLine("  table: " + string.Join(" ", heads));
                int rs = n == 0 ? 0 : (int)((d.Length - off) / n);
                for (int i = 0; i < n && rs > 0; i++)
                    Console.WriteLine($"  #{i,2}: " + BitConverter.ToString(d, (int)off + i * rs, rs));
            }
        }
        return 0;
    }

    /// <summary>Hex view of one archive entry (by index), first <paramref name="rows"/> rows.</summary>
    /// <summary>Every enemy unit class placed on any stage: its set-info class(es), field count, and the stages/variants it appears on.</summary>
    static int UnitClasses(string dir)
    {
        var rows = new Dictionary<string, (HashSet<string> Info, HashSet<int> Fields, SortedSet<string> Where, int Count)>(StringComparer.OrdinalIgnoreCase);
        var templ = new List<string>();
        foreach (var f in Directory.GetFiles(dir, "s*.arc").Where(f => !Path.GetFileName(f).Contains("Sub")).Order())
        {
            string id = Path.GetFileNameWithoutExtension(f);
            StageDocument doc;
            try { doc = StageDocument.Open(f, id); } catch (Exception ex) { Console.WriteLine($"{id}: {ex.Message}"); continue; }
            var kind = Environment.GetEnvironmentVariable("KIND") == "Object" ? EntityKind.Object : EntityKind.Enemy;
            foreach (var e in doc.Entities.Where(e => e.Kind == kind))
            {
                if (!rows.TryGetValue(e.UnitClass, out var r)) r = ([], [], [], 0);
                r.Info.Add(e.InfoClass); r.Fields.Add(e.Info.Fields.Count); r.Where.Add($"{id}/{e.Variant}");
                if (Environment.GetEnvironmentVariable("TEMPLATES") == "1" && !e.IsAdded) templ.Add($"{e.UnitClass}|{e.InfoClass}|{id}|{e.Variant}");
                foreach (var fld in e.Info.Fields.Where(fl => fl.Values.Count != 1 || fl.Values[0] is not byte[]))
                    r.Info.Add($"[{fld.Def.Name}:{fld.Values.Count}{(fld.Values.FirstOrDefault() is byte[] ? "b" : "o")}]");
                rows[e.UnitClass] = (r.Info, r.Fields, r.Where, r.Count + 1);
            }
        }
        foreach (var (k, r) in rows.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            if (templ.Count == 0) Console.WriteLine($"{k,-20} n={r.Count,5} info={string.Join(",", r.Info)} fields={string.Join(",", r.Fields)} on {r.Where.Count}: {string.Join(" ", r.Where.Take(6))}{(r.Where.Count > 6 ? " …" : "")}");
        // Template hints: per (unit, info class) prefer a Mercenaries map (merce), else the first stage it appears on.
        foreach (var g in templ.Select(t => t.Split('|')).GroupBy(t => (t[0], t[1])).OrderBy(g => g.Key.Item1, StringComparer.OrdinalIgnoreCase))
        {
            var best = g.FirstOrDefault(t => t[3] == "merce") ?? g.First();
            Console.WriteLine($"        [(\"{g.Key.Item1}\", \"{g.Key.Item2}\")] = (\"{best[2]}\", \"{best[3]}\"),");
        }
        return 0;
    }

    /// <summary>For one set-info class across all stages: per field, distinct values per unit class (shows which fields follow the type).</summary>
    static int InfoFields(string dir, string infoClass)
    {
        var vals = new Dictionary<string, Dictionary<string, Dictionary<string, int>>>(); // field -> unit -> value -> count
        var order = new List<string>();
        foreach (var f in Directory.GetFiles(dir, "s*.arc").Where(f => !Path.GetFileName(f).Contains("Sub")).Order())
        {
            StageDocument doc;
            try { doc = StageDocument.Open(f, Path.GetFileNameWithoutExtension(f)); } catch (Exception) { continue; }
            foreach (var e in doc.Entities.Where(e => e.InfoClass == infoClass))
                foreach (var fl in e.Info.Fields)
                {
                    if (!vals.TryGetValue(fl.Def.Name, out var byUnit)) { vals[fl.Def.Name] = byUnit = []; order.Add(fl.Def.Name); }
                    if (!byUnit.TryGetValue(e.UnitClass, out var c)) byUnit[e.UnitClass] = c = [];
                    string v = fl.Values is [byte[] b] ? RE5Editor.Core.Editing.FieldCatalog.Format(fl.Def.Type, b) : $"<{fl.Values.Count}>";
                    c[v] = c.GetValueOrDefault(v) + 1;
                }
        }
        foreach (var name in order)
        {
            var byUnit = vals[name];
            int total = byUnit.Values.SelectMany(d => d.Keys).Distinct().Count();
            Console.WriteLine($"{name} ({total} distinct)");
            if (total == 1) continue;
            foreach (var (u, c) in byUnit.OrderBy(k => k.Key))
                Console.WriteLine($"    {u,-12} {string.Join("  ", c.OrderByDescending(k => k.Value).Take(5).Select(k => $"{k.Key}×{k.Value}"))}{(c.Count > 5 ? $"  (+{c.Count - 5})" : "")}");
        }
        return 0;
    }

    /// <summary>Lists the entries of an archive whose (decompressed) data contains an ASCII text, with the count and first offset.</summary>
    /// <summary>Decodes every texture whose path contains the text to a .bmp in the folder (for looking at menu pictures; output stays outside the repo).</summary>
    static int TexBmp(string arcPath, string contains, string outDir)
    {
        var arc = ArcArchive.Open(arcPath);
        Directory.CreateDirectory(outDir);
        foreach (var e in arc.Entries.Where(e => e.TypeHash == ResourceTypes.Texture && e.Path.Contains(contains, StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var tex = TexFile.Parse(arc.Extract(e));
                byte[] bgra = DxtDecoder.DecodeBgra(tex);
                int w = tex.Width, h = tex.Height;
                using var fs = File.Create(Path.Combine(outDir, e.Path.Replace('\\', '_') + ".bmp"));
                using var bw = new BinaryWriter(fs);
                bw.Write((byte)'B'); bw.Write((byte)'M'); bw.Write(54 + w * h * 4); bw.Write(0); bw.Write(54);
                bw.Write(40); bw.Write(w); bw.Write(-h); bw.Write((short)1); bw.Write((short)32); bw.Write(0); bw.Write(w * h * 4); bw.Write(2835); bw.Write(2835); bw.Write(0); bw.Write(0);
                bw.Write(bgra, 0, w * h * 4);
                Console.WriteLine($"{e.Path}: {w}x{h}");
            }
            catch (Exception ex) { Console.WriteLine($"{e.Path}: {ex.Message}"); }
        }
        return 0;
    }

    static int StrFind(string arcPath, string[] needles)
    {
        var arc = ArcArchive.Open(arcPath);
        foreach (var e in arc.Entries)
        {
            byte[] d;
            try { d = arc.Extract(e); } catch (Exception) { continue; }
            foreach (var n in needles)
            {
                var nb = System.Text.Encoding.ASCII.GetBytes(n);
                int first = d.AsSpan().IndexOf(nb), count = 0;
                if (first < 0) continue;
                for (int o = first; o >= 0 && o < d.Length; ) { count++; int k = d.AsSpan(o + 1).IndexOf(nb); o = k < 0 ? -1 : o + 1 + k; }
                Console.WriteLine($"{e.Index,4} {e.TypeName,-18} {e.Path,-50} '{n}' x{count} first 0x{first:X}");
            }
        }
        return 0;
    }

    /// <summary>Separate pieces in a model (triangles joined by shared positions), with their sizes: is a scenery model one object or many?</summary>
    static int ModelParts(string arcPath, string entryPath)
    {
        var arc = ArcArchive.Open(arcPath);
        var e = arc.Entries.First(x => x.Path.Equals(entryPath, StringComparison.OrdinalIgnoreCase) && x.TypeHash == ResourceTypes.Model);
        var m = RE5Editor.Core.Stage.Mod156.Read(e.Path, arc.Extract(e), out _);
        var key = new Dictionary<System.Numerics.Vector3, int>();
        int[] id = m.Positions.Select(p => key.TryGetValue(p, out var k) ? k : key[p] = key.Count).ToArray();
        var parent = Enumerable.Range(0, key.Count).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        for (int t = 0; t + 2 < m.Triangles.Length; t += 3)
        {
            int a0 = Find(id[m.Triangles[t]]);
            foreach (int k in new[] { m.Triangles[t + 1], m.Triangles[t + 2] }) parent[Find(id[k])] = a0;
        }
        var parts = m.Triangles.Distinct().GroupBy(v => Find(id[v])).Select(g =>
        {
            var pts = g.Select(v => m.Positions[v]).ToList();
            var min = pts.Aggregate(System.Numerics.Vector3.Min); var max = pts.Aggregate(System.Numerics.Vector3.Max);
            return (Size: max - min, Center: (min + max) / 2, Verts: pts.Count);
        }).OrderByDescending(p => p.Verts).ToList();
        Console.WriteLine($"{e.Path}: {m.Positions.Length} vertices, {m.Triangles.Length / 3} triangles, {parts.Count} separate pieces; whole model {m.BoundsMax - m.BoundsMin}");
        if (Environment.GetEnvironmentVariable("OBJ") is { Length: > 0 } obj)
        {
            using var w = new StreamWriter(obj);
            foreach (var v in m.Positions) w.WriteLine(FormattableString.Invariant($"v {v.X} {v.Y} {v.Z}"));
            for (int t = 0; t + 2 < m.Triangles.Length; t += 3) w.WriteLine($"f {m.Triangles[t] + 1} {m.Triangles[t + 1] + 1} {m.Triangles[t + 2] + 1}");
            Console.WriteLine($"Wrote {obj}");
        }
        foreach (var p in parts.Take(25)) Console.WriteLine($"  {p.Verts,6} verts  size {p.Size.X,7:0} x {p.Size.Y,6:0} x {p.Size.Z,7:0}  at {p.Center.X,8:0} {p.Center.Y,6:0} {p.Center.Z,8:0}");
        return 0;
    }

    /// <summary>Tries every enemy type whose record kind the stage lacks: add one of each at the start, then a verified build.</summary>
    static int NewKindScan(string arcPath, string stageId, string outRoot)
    {
        GuardOutput(outRoot);
        string archive = Environment.GetEnvironmentVariable("RE5_ARCHIVE_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5\nativePC_MT\Image\Archive";
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(archive);
        var doc = StageDocument.Open(arcPath, stageId);
        doc.ExternalTemplate = lib.Find;
        doc.StoryScriptTemplate = lib.StoryScript;
        doc.StoryLayoutTemplate = lib.StoryLayout;
        doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
        var c = doc.PlayerStarts?.Starts.FirstOrDefault()?.Position ?? doc.Entities.First(e => e.Variant == "merce" && e.SpawnsAtStart).Position;
        var units = (Environment.GetEnvironmentVariable("UNITS")?.Split(',') ?? RE5Editor.Core.Analysis.EnemyTemplateLibrary.Hints.Keys.Select(k => k.Unit)
            .Where(u => u.StartsWith("uEm")).Distinct().Order(StringComparer.Ordinal).ToArray()).ToList();
        int i = 0;
        foreach (var u in units)
        {
            if (RE5Editor.Core.Editing.AddEnemyCommand.Sources(doc, "merce", u).Count > 0 || RE5Editor.Core.Editing.AddEnemyCommand.Donor(doc, "merce", u) is not null) continue;
            try
            {
                var cmd = RE5Editor.Core.Editing.AddEnemyCommand.Create(doc, "merce", u, RE5Editor.Core.Editing.AddEnemyCommand.RandomSkin, c + new System.Numerics.Vector3(300 * MathF.Cos(i * 0.5f), 0, 300 * MathF.Sin(i * 0.5f)));
                cmd.Do(); i++;
                Console.WriteLine($"  OK   {u,-22} {cmd.Created!.InfoClass,-16} {RE5Editor.Core.Analysis.EnemyCatalog.NameOf(u)}  life {cmd.Created.Info.GetInteger("mLife")}");
            }
            catch (Exception ex) when (ex is InvalidOperationException or RE5Editor.Core.Xfs.XfsFormatException) { Console.WriteLine($"  FAIL {u,-22} {ex.Message}"); }
        }
        foreach (var l in lib.Log) Console.WriteLine("  template " + l);
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.WriteLine(result.Success ? "BUILD VERIFIED" : result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>Research: can every XFS schema block in the given archives be rebuilt byte for byte from its class list?</summary>
    static int XfsSchemaCheck(string archiveDir)
    {
        int same = 0, diff = 0; var firstDiffs = new List<string>();
        var infoClasses = new Dictionary<string, HashSet<string>>();
        foreach (var path in Directory.GetFiles(archiveDir, "s*.arc"))
        {
            RE5Editor.Core.Arc.ArcArchive arc;
            try { arc = RE5Editor.Core.Arc.ArcArchive.Open(path); } catch { continue; }
            foreach (var e in arc.Entries)
            {
                byte[] d;
                try { d = arc.Extract(e); } catch { continue; }
                if (!RE5Editor.Core.Xfs.XfsDocument.IsXfs(d)) continue;
                RE5Editor.Core.Xfs.XfsDocument x;
                try { x = RE5Editor.Core.Xfs.XfsDocument.Parse(d); } catch { continue; }
                var orig = x.SchemaBlock.ToArray();
                bool ok = false;
                foreach (int al in new[] { 1, 4, 8, 16 })
                    if (RE5Editor.Core.Xfs.XfsDocument.BuildSchema(x.Version, x.Kind, x.Classes, al).AsSpan().SequenceEqual(orig)) { ok = true; break; }
                if (ok) same++; else { diff++; if (firstDiffs.Count < 5) firstDiffs.Add($"{Path.GetFileName(path)} {e.Path}"); }
            }
        }
        Console.WriteLine($"Schema blocks rebuilt identically: {same}, different: {diff}");
        foreach (var f in firstDiffs) Console.WriteLine("  differs: " + f);
        return 0;
    }

    /// <summary>Enemy lineup (types, record kind, count, boss) of every Mercenaries map in normal Mercenaries.</summary>
    static int LineupScan(string archiveDir)
    {
        foreach (var st in RE5Editor.Core.Game.StageCatalog.Mercenaries)
        {
            var path = Path.Combine(archiveDir, st.Id + ".arc");
            if (!File.Exists(path)) continue;
            var doc = StageDocument.Open(path, st.Id);
            Console.WriteLine($"{st.Id} {st.Name}");
            foreach (var l in RE5Editor.Core.Editing.EnemyLineup.Of(doc, "merce"))
                Console.WriteLine($"  {(l.Boss ? "BOSS " : "     ")}{l.Unit,-14} {l.InfoClass,-16} {l.Count,4}  {RE5Editor.Core.Analysis.EnemyCatalog.NameOf(l.Unit)}");
        }
        return 0;
    }

    /// <summary>In-game test M21: gives the stage's normal Mercenaries enemies the lineup of another Mercenaries map, and builds.</summary>
    static int LineupTest(string arcPath, string stageId, string sourceStage, string outRoot)
    {
        GuardOutput(outRoot);
        string archive = Environment.GetEnvironmentVariable("RE5_ARCHIVE_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5\nativePC_MT\Image\Archive";
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(archive);
        var doc = StageDocument.Open(arcPath, stageId);
        doc.ExternalTemplate = lib.Find;
        doc.StoryScriptTemplate = lib.StoryScript;
        doc.StoryLayoutTemplate = lib.StoryLayout;
        doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
        var src = StageDocument.Open(Path.Combine(archive, sourceStage + ".arc"), sourceStage);
        var r = RE5Editor.Core.Editing.EnemyLineup.Apply(doc, "merce", RE5Editor.Core.Editing.EnemyLineup.Of(src, "merce"), sourceStage);
        foreach (var l in r.Log) Console.WriteLine(l);
        r.Command?.Do();
        foreach (var l in lib.Log) Console.WriteLine("  template " + l);
        // Project round trip, then undo/redo: the same enemies, types and spawn records each time.
        string Sig(StageDocument d) => string.Join("|", d.Entities.Where(e => e.Variant == "merce" && e.Kind == EntityKind.Enemy)
            .Select(e => $"{e.Id}:{e.UnitClass}:{e.Position}"))
            + string.Join(",", d.SpawnReferences.Select(x => $"{x.Type}/{x.No0}/{x.No1}"));
        string after = Sig(doc);
        var proj = new RE5Editor.Core.Project.EditorProject { StageId = stageId, SourceArchiveSha256 = doc.ArchiveSha256 };
        proj.CaptureFrom(doc);
        string pj = Path.Combine(Path.GetTempPath(), $"re5axis_lineup_{Environment.ProcessId}.axis");
        proj.Save(pj);
        var doc2 = StageDocument.Open(arcPath, stageId);
        doc2.ExternalTemplate = lib.Find;
        doc2.StoryScriptTemplate = lib.StoryScript;
        doc2.StoryLayoutTemplate = lib.StoryLayout; doc2.StoryAreaScriptTemplate = lib.StoryAreaScript;
        doc2.StoryAreaScriptTemplate = lib.StoryAreaScript;
        var problems = RE5Editor.Core.Project.EditorProject.Load(pj).ApplyTo(doc2);
        File.Delete(pj);
        Console.WriteLine($"Project round trip: {(Sig(doc2) == after ? "identical" : "DIFFERS")}, {problems.Count} problems{(problems.Count > 0 ? ": " + string.Join("; ", problems) : "")}");
        var fresh = Sig(StageDocument.Open(arcPath, stageId));
        r.Command?.Undo();
        bool undoOk = Sig(doc) == fresh;
        r.Command?.Do();
        Console.WriteLine($"Undo back to the original: {undoOk}; redo same as before: {Sig(doc) == after}");
        if (Environment.GetEnvironmentVariable("KILLS") is { } kv)
        {
            var ks = doc.KillTriggers.Where(k => k.Variant == "merce" && k.FsmName == "BossEmSet").ToList();
            var vs = kv.Split(',').Select(int.Parse).ToList();
            for (int i = 0; i < Math.Min(ks.Count, vs.Count); i++) new SetKillThresholdCommand(ks[i], vs[i]).Do();
            Console.WriteLine($"Bosses after {kv} kills");
        }
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>
    /// In-game test M20 "fever dream": every edit kind that already passed in game, together on s400 (merce):
    /// lighting (M18), time bonuses 52 s (M19), all town majini one skin (M13), enemies from other maps around the start (M14),
    /// bosses after 3/6/9 kills (M8), weapons and items the map never had (M16), props from story maps (M17a, no vehicles).
    /// Source folder must hold s400.arc + CoreResource.arc (start point); RE5_ARCHIVE_DIR = game Archive folder for type data.
    /// </summary>
    static int FeverTest(string arcPath, string outRoot)
    {
        GuardOutput(outRoot);
        const string v = "merce";
        string archive = Environment.GetEnvironmentVariable("RE5_ARCHIVE_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5\nativePC_MT\Image\Archive";
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(archive);
        var doc = StageDocument.Open(arcPath, "s400");
        doc.ExternalTemplate = lib.Find;
        doc.StoryScriptTemplate = lib.StoryScript;
        doc.StoryLayoutTemplate = lib.StoryLayout;
        doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var c = doc.PlayerStarts?.Starts.FirstOrDefault()?.Position ?? throw new InvalidOperationException("CoreResource.arc not found next to the stage archive.");
        System.Numerics.Vector3 Ring(int i, int n, float r)
        {
            double a = 2 * Math.PI * i / n;
            var t = c + new System.Numerics.Vector3((float)(r * Math.Cos(a)), 0, (float)(r * Math.Sin(a)));
            for (int k = 0; k < 12 && nav is not null && !nav.IsOnMesh(t); k++) t = c + (t - c) * 0.85f;
            return nav?.SurfaceNear(t.X, t.Z, c.Y) is { } sy && MathF.Abs(sy - c.Y) < 80 ? t with { Y = sy } : t with { Y = c.Y };
        }
        // 1. Lighting: blood-red dusk haze, dimmer sun (M18 fields).
        var lt = doc.Lighting!;
        lt.Apply(lt.Original with { FogStart = 300, FogEnd = 3500, FogColor = new(0.75f, 0.08f, 0.05f, 0.85f), LightScale = 0.55f, BloomScale = 1.5f });
        Console.WriteLine($"Lighting: {lt.Links.Count(l => l.IsDirty)} files (red haze 3–35 m, sun 55%, glow 150%)");
        // 2. Time bonuses 52 s.
        var tb = doc.Entities.Where(e => e.Variant == v && e.UnitClass == "uOm0100").ToList();
        new RE5Editor.Core.Editing.SetFieldCommand(tb, "mLife", "52").Do();
        Console.WriteLine($"Time bonuses: {tb.Count} → 52 s");
        // 3. Every town majini wears the same clothes.
        var town = doc.Entities.Where(e => e.Variant == v && e.UnitClass == "uEm10").ToList();
        new RE5Editor.Core.Editing.SetFieldCommand(town, "mMontageNo", "12").Do();
        Console.WriteLine($"Skins: {town.Count} town majini → skin 13");
        // 4. Bosses early.
        var ks = doc.KillTriggers.Where(k => k.Variant == v && k.FsmName == "BossEmSet").ToList();
        int[] kills = [3, 6, 9];
        for (int i = 0; i < Math.Min(ks.Count, 3); i++) new SetKillThresholdCommand(ks[i], kills[i]).Do();
        Console.WriteLine($"Bosses: Executioners after {string.Join("/", kills.Take(ks.Count))} kills");
        // 5. Enemies from other maps, ring at 450–600 around the start.
        string[] enemies = ["uEm14", "uEm14", "uEm14", "uEm14", "uEm24", "uEm24", "uEm26", "uEm12", "uEm12", "uEm12"];
        for (int i = 0; i < enemies.Length; i++)
        {
            var t = Ring(i, enemies.Length, 450 + 150 * (i % 2));
            if (nav is not null && !nav.IsOnMesh(t)) { Console.WriteLine($"  skip {enemies[i]}: off navmesh"); continue; }
            var cmd = RE5Editor.Core.Editing.AddEnemyCommand.Create(doc, v, enemies[i], enemies[i] == "uEm14" ? 7u : RE5Editor.Core.Editing.AddEnemyCommand.RandomSkin, t);
            cmd.Do();
        }
        Console.WriteLine($"Enemies: {doc.Entities.Count(e => e.IsAdded && e.Kind == EntityKind.Enemy)} added (soldiers, giants, red-hood executioner, village majini)");
        // 6. Weapons and items, ring at 220.
        string[] items = ["uWp0d", "uWp1b", "uWp1c", "uWp16", "uWp36", "uWp3c", "uIt0211", "uIt0204", "uIt0203", "uIt0202", "uIt0209", "uIt0304"];
        for (int i = 0; i < items.Length; i++) RE5Editor.Core.Analysis.AddItemCommand.Create(doc, v, items[i], Ring(i, items.Length, 220)).Do();
        Console.WriteLine($"Items: {items.Length} added (rocket launcher, magnum, sniper, shotgun, eggs, ammo, spray)");
        // 7. Props from story maps, ring at 800 (M17a set, no vehicles).
        string[] props = ["uOm090b_SteelBox", "uOm0889", "uOm0889", "uOm0889", "uOm08c8", "uOm091d", "uOm091d", "uOm092d", "uOm1312", "uOm0889"];
        for (int i = 0; i < props.Length; i++) RE5Editor.Core.Analysis.AddPropCommand.Create(doc, v, props[i], Ring(i, props.Length, 800)).Do();
        Console.WriteLine($"Props: {props.Length} added (steel container, crates, gas cylinders, road barriers, stone idol, wheelchair)");
        foreach (var l in lib.Log) Console.WriteLine("  template " + l);
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>In-game test M19: every time bonus (uOm0100) of one mode gets the given seconds (custom values such as 52).</summary>
    static int BonusTest(string arcPath, string outRoot, string seconds, string variant)
    {
        GuardOutput(outRoot);
        var stage = StageDocument.Open(arcPath, Path.GetFileNameWithoutExtension(arcPath));
        var bonuses = stage.Entities.Where(e => e.Variant == variant && e.UnitClass.Equals("uOm0100", StringComparison.OrdinalIgnoreCase)).ToList();
        Console.WriteLine($"{bonuses.Count} time bonuses in {variant}: {string.Join(", ", bonuses.Select(e => e.Info.GetInteger("mLife")))} s");
        new RE5Editor.Core.Editing.SetFieldCommand(bonuses, "mLife", seconds).Do();
        var r = RE5Editor.Core.Build.ModBuilder.Build(stage, outRoot, p => p.Contains("steamapps", StringComparison.OrdinalIgnoreCase));
        var back = StageDocument.Open(r.OutputArchive, stage.StageId, "");
        var after = back.Entities.Where(e => e.Variant == variant && e.UnitClass.Equals("uOm0100", StringComparison.OrdinalIgnoreCase)).Select(e => e.Info.GetInteger("mLife")).ToList();
        Console.WriteLine($"After rebuild: {string.Join(", ", after)} s");
        Console.WriteLine(r.Report.Split('\n').LastOrDefault(l => l.Contains("SHA-256"))?.Trim());
        Console.WriteLine(r.Success ? "BUILD VERIFIED" : "VERIFY FAILED");
        return r.Success ? 0 : 6;
    }

    /// <summary>Lighting values (fog, ambient, sun …) of every light link scheduler in a stage archive.</summary>
    /// <summary>Every track of the stage's light links as a tree (type, keys, value of one-key tracks).</summary>
    static int LightTree(string arcPath)
    {
        var arc = ArcArchive.Open(arcPath);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var e in arc.Entries.Where(e => e.Path.Contains(@"\light\LightLnk\", StringComparison.OrdinalIgnoreCase)).Take(1))
        {
            var sdl = new RE5Editor.Core.Stage.SchedulerFile(arc.Extract(e));
            Console.WriteLine(e.Path);
            int Depth(RE5Editor.Core.Stage.SchedulerFile.Track t) { int d = 0; var c = t; while (c.Parent > 0 && c.Parent < sdl.Tracks.Count && d < 20) { c = sdl.Tracks[c.Parent]; d++; } return d; }
            foreach (var t in sdl.Tracks)
            {
                string v = t.Keys == 1 && t.FloatCount > 0 && t.ValueOffset > 0 ? string.Join(", ", sdl.Get(t).Select(x => x.ToString("0.###", inv))) : "";
                Console.WriteLine($"{new string(' ', Depth(t) * 2)}{t.Name} [{t.Type:X2} k{t.Keys}] {v}");
            }
        }
        return 0;
    }

    static int LightScan(string arcPath)
    {
        var arc = ArcArchive.Open(arcPath);
        foreach (var e in arc.Entries.Where(e => e.Path.Contains(@"\light\LightLnk\", StringComparison.OrdinalIgnoreCase)))
        {
            var sdl = new RE5Editor.Core.Stage.SchedulerFile(arc.Extract(e));
            Console.WriteLine(e.Path);
            foreach (var n in new[] { "mFogStart", "mFogEnd", "mFogColor", "mFogAttenuation", "mAmbientColor", "mBloomColor", "mGamma", "mMajiniEyeColor" })
                foreach (var t in sdl.Editable(n)) Console.WriteLine($"  {n,-18} {string.Join(", ", sdl.Get(t).Select(v => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)))}");
        }
        return 0;
    }

    /// <summary>In-game test M18: sets lighting values in every light link of the stage ("mFogEnd=1200" "mFogColor=1,0.1,0.1,0.9").</summary>
    static int LightTest(string arcPath, string outRoot, string[] sets)
    {
        GuardOutput(outRoot);
        var arc = ArcArchive.Open(arcPath);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        // "name=v1,v2…" sets the value; "name*f" multiplies the colour (first three numbers) by f.
        var changes = sets.Where(x => x.Contains('=')).Select(x => x.Split('=')).Select(p => (Name: p[0], Values: p[1].Split(',').Select(v => float.Parse(v, inv)).ToArray())).ToList();
        var scales = sets.Where(x => x.Contains('*')).Select(x => x.Split('*')).Select(p => (Name: p[0], Factor: float.Parse(p[1], inv))).ToList();
        var replaced = new Dictionary<ArcEntry, byte[]>();
        foreach (var e in arc.Entries.Where(e => e.Path.Contains(@"\light\LightLnk\", StringComparison.OrdinalIgnoreCase)))
        {
            var sdl = new RE5Editor.Core.Stage.SchedulerFile(arc.Extract(e));
            int n = 0;
            foreach (var (name, vals) in changes) foreach (var t in sdl.Editable(name)) { sdl.Set(t, vals); n++; }
            foreach (var (name, f) in scales) foreach (var t in sdl.Editable(name))
            {
                var v = sdl.Get(t);
                for (int k = 0; k < Math.Min(3, v.Length); k++) v[k] *= f;
                sdl.Set(t, v); n++;
            }
            if (n > 0) { replaced[e] = sdl.Data; Console.WriteLine($"  {e.Path}: {n} values set"); }
        }
        var list = arc.Entries.Select(e => replaced.TryGetValue(e, out var d) ? ArcWriteEntry.Replace(e, d) : ArcWriteEntry.Preserve(arc, e)).ToList();
        string outPath = Path.Combine(outRoot, "nativePC_MT", "Image", "Archive", Path.GetFileName(arcPath));
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        ArcWriter.WriteAtomic(outPath, ArcWriter.Build(list));
        var back = ArcArchive.Open(outPath);
        int same = 0, ok = 0;
        foreach (var e in back.Entries)
        {
            var orig = arc.Entries.First(x => x.Index == e.Index);
            var d = back.Extract(e);
            if (replaced.TryGetValue(orig, out var want)) { if (d.AsSpan().SequenceEqual(want)) ok++; }
            else if (d.AsSpan().SequenceEqual(arc.Extract(orig))) same++;
        }
        bool verified = ok == replaced.Count && same == arc.Entries.Count - replaced.Count;
        Console.WriteLine($"Entries {back.Entries.Count}: {ok} replaced as intended, {same} identical. Output SHA-256 {RE5Editor.Core.Integrity.ArcIntegrity.Sha256File(outPath)}");
        Console.WriteLine(verified ? "BUILD VERIFIED" : "VERIFY FAILED");
        return verified ? 0 : 6;
    }

    /// <summary>Writes one decompressed entry to a file (for local analysis outside the repository only).</summary>
    static int ArcExtract(string arcPath, int index, string outFile)
    {
        GuardOutput(Path.GetDirectoryName(Path.GetFullPath(outFile))!);
        var arc = ArcArchive.Open(arcPath);
        File.WriteAllBytes(outFile, arc.Extract(arc.Entries.First(x => x.Index == index)));
        return 0;
    }

    static int ArcHex(string arcPath, int index, int rows)
    {
        var arc = ArcArchive.Open(arcPath);
        var e = arc.Entries.First(x => x.Index == index);
        byte[] d = arc.Extract(e);
        Console.WriteLine($"{e.Path} {e.TypeName} {d.Length} bytes");
        for (int r = 0; r < Math.Min(rows, RE5Editor.Core.Analysis.HexDump.RowCount(d.Length)); r++)
        {
            var (o, h, a) = RE5Editor.Core.Analysis.HexDump.Row(d, r);
            Console.WriteLine($"{o}  {h}  {a}");
        }
        return 0;
    }

    /// <summary>Value counts of one set-info field per enemy unit class, over all variants of the given stages.</summary>
    /// <summary>
    /// Every enemy type of the game, one of each, added to every mode of each map (story maps: "(root)") near an enemy
    /// there; then project round trip and build. Prints per map: added, refused (with reason), build result.
    /// </summary>
    static int AddAll(string outRoot, string[] arcPaths)
    {
        GuardOutput(outRoot);
        string game = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        string dir = Path.Combine(game, "nativePC_MT", "Image", "Archive");
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(dir);
        var units = RE5Editor.Core.Analysis.EnemyCatalog.UnitClasses(dir);
        int bad = 0;
        foreach (var path in arcPaths)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            StageDocument doc;
            try { doc = StageDocument.Open(path, id); }
            catch (Exception ex) { Console.WriteLine($"{id}: not opened ({ex.Message})"); continue; }
            doc.ExternalTemplate = lib.Find;
            doc.StoryScriptTemplate = lib.StoryScript;
            doc.StoryLayoutTemplate = lib.StoryLayout;
            doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
            int added = 0; var refused = new SortedDictionary<string, List<string>>();
            var variants = doc.Entities.Where(e => e.Kind == EntityKind.Enemy).Select(e => e.Variant).Distinct().ToList();
            if (variants.Count == 0 && doc.CanMakeStoryDonor) variants.Add("(root)"); // story map without enemy files
            foreach (var v in variants)
            {
                var anchorPos = doc.Entities.FirstOrDefault(e => e.Variant == v && e.Kind == EntityKind.Enemy && e.SpawnTables.Any())?.Position
                                ?? (v == "(root)" && doc.PlayerStarts?.Starts.FirstOrDefault() is { } ps0 ? ps0.Position + new System.Numerics.Vector3(0, 0, 3000) : null);
                if (anchorPos is not { } anchorAt) continue;
                foreach (var u in units)
                {
                    if (!RE5Editor.Core.Editing.AddEnemyCommand.CanAdd(doc, v, u)) { (refused.TryGetValue("not offered", out var l) ? l : refused["not offered"] = []).Add(u); continue; }
                    try
                    {
                        var cmd = RE5Editor.Core.Editing.AddEnemyCommand.Create(doc, v, u, RE5Editor.Core.Editing.AddEnemyCommand.RandomSkin, anchorAt + new System.Numerics.Vector3(100, 0, 0));
                        cmd.Do();
                        if (cmd.Created is null) throw new InvalidOperationException("nothing created");
                        added++;
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
                    { var k = ex.Message.Length > 60 ? ex.Message[..60] : ex.Message; (refused.TryGetValue(k, out var l) ? l : refused[k] = []).Add(u); }
                }
            }
            var proj = new RE5Editor.Core.Project.EditorProject { StageId = id, SourceArchiveSha256 = doc.ArchiveSha256 };
            proj.CaptureFrom(doc);
            string pj = Path.Combine(Path.GetTempPath(), $"re5_addall_{Environment.ProcessId}.axis");
            proj.Save(pj);
            var doc2 = StageDocument.Open(path, id);
            doc2.ExternalTemplate = lib.Find;
            doc2.StoryScriptTemplate = lib.StoryScript;
            doc2.StoryLayoutTemplate = lib.StoryLayout; doc2.StoryAreaScriptTemplate = lib.StoryAreaScript;
            doc2.StoryAreaScriptTemplate = lib.StoryAreaScript;
            var problems = RE5Editor.Core.Project.EditorProject.Load(pj).ApplyTo(doc2);
            File.Delete(pj);
            int same = doc.Entities.Where(e => e.IsAdded).Count(e => doc2.Entities.FirstOrDefault(x => x.Id == e.Id) is { } e2 && e2.UnitClass == e.UnitClass && e2.SpawnTables.SequenceEqual(e.SpawnTables));
            var result = RE5Editor.Core.Build.ModBuilder.Build(doc, Path.Combine(outRoot, id), p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
            if (!result.Success || problems.Count > 0 || same != added) bad++;
            Console.WriteLine($"{id}: added {added}, round trip same {same}, problems {problems.Count}, build {(result.Success ? "VERIFIED" : "FAILED")}");
            foreach (var (k, l) in refused) Console.WriteLine($"   refused ({k}): {string.Join(" ", l.Distinct())}");
            foreach (var p in problems.Take(3)) Console.WriteLine("   problem: " + p);
            if (!result.Success) Console.WriteLine(result.Report);
        }
        return bad == 0 ? 0 : 6;
    }

    /// <summary>Per map and mode: how many enemies are listed in which spawn tables (FSM files), and how many in none.</summary>
    /// <summary>
    /// In-game check (M29) of why enemies added on story maps do not appear. In the group nearest the player start:
    /// existing record #0 becomes a soldier-look Majini (uEm14 skin 8), existing record #1 a Gatling gun Majini (uEm23), both
    /// moved next to the start; plus two appended copies next to the start: one Gatling gun Majini, one soldier-look Majini.
    /// Existing ones seen but copies not = appending is the problem; none seen = the edit or the type change is.
    /// </summary>
    /// <summary>Control test: every enemy of one layout file (e.g. s114_em14) becomes a soldier-look Majini, nothing added.</summary>
    static int StoryRetypeGroup(string arcPath, string stageId, string outRoot, string layout)
    {
        GuardOutput(outRoot);
        string game = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(Path.Combine(game, "nativePC_MT", "Image", "Archive"));
        var doc = StageDocument.Open(arcPath, stageId);
        doc.ExternalTemplate = lib.Find;
        doc.StoryScriptTemplate = lib.StoryScript;
        doc.StoryLayoutTemplate = lib.StoryLayout;
        doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
        int n = 0;
        foreach (var e in doc.Entities.Where(e => (layout == "all" || e.GroupName == layout) && e.Kind == EntityKind.Enemy && e.UnitClass == "uEm10").ToList())
        { doc.SetUnitClass(e, "uEm14"); e.Info.Field("mMontageNo")!.Values[0] = BitConverter.GetBytes(7u); n++; }
        Console.WriteLine($"{n} records of {layout} -> uEm14 skin 8");
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.WriteLine(result.Success ? "BUILD VERIFIED" : result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>Per enemy layout file: how many enemies, their closest distance to each player start, and their tables.</summary>
    /// <summary>Per FSM: its first state's actions, and whether a trigger box (sXXX_fsm) starts it. Finds scripts that set enemies on load.</summary>
    /// <summary>
    /// In-game test M30: enemies that appear on a story map with no event of their own. Appends records (copies of map
    /// records, retyped), writes a NEW AI FSM (copy of a single-state "EnemySet + Finish" FSM from another map, e.g. s119
    /// fsm\emset01, renamed, its set list pointing at the new records), and a NEW trigger box in the map's sXXX_fsm table
    /// that covers the whole map and starts that FSM. Spec: unit[:skin]@x,z;...  (y from the navmesh).
    /// </summary>
    static int BoxTest(string arcPath, string stageId, string outRoot, string templateArc, string spec)
    {
        GuardOutput(outRoot);
        string game = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(Path.Combine(game, "nativePC_MT", "Image", "Archive"));
        var doc = StageDocument.Open(arcPath, stageId);
        doc.ExternalTemplate = lib.Find;
        doc.StoryScriptTemplate = lib.StoryScript;
        doc.StoryLayoutTemplate = lib.StoryLayout;
        doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        // 1. records
        var added = new List<PlacedEntity>();
        foreach (var item in spec.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = item.Split('@'); var us = at[0].Split(':'); var xz = at[1].Split(',');
            var pos = new System.Numerics.Vector3(float.Parse(xz[0], System.Globalization.CultureInfo.InvariantCulture), 0, float.Parse(xz[1], System.Globalization.CultureInfo.InvariantCulture));
            var near = doc.Entities.Where(e => e.Kind == EntityKind.Enemy && StageDocument.CanDuplicate(e) && !doc.NextIndexClaimed(e)).ToList();
            var src = near.Where(e => e.UnitClass == us[0]).OrderBy(e => System.Numerics.Vector2.Distance(new(e.Position.X, e.Position.Z), new(pos.X, pos.Z))).FirstOrDefault()
                      ?? near.Where(e => lib.Find(us[0], e.InfoClass) is not null).OrderBy(e => System.Numerics.Vector2.Distance(new(e.Position.X, e.Position.Z), new(pos.X, pos.Z))).First();
            pos.Y = src.Position.Y;
            if (nav?.SurfaceNear(pos.X, pos.Z, pos.Y) is { } sy) pos.Y = sy;
            var e = doc.AddUnlistedCopy(src);
            if (e.UnitClass != us[0]) doc.SetUnitClass(e, us[0]);
            if (us.Length > 1) e.Info.Field("mMontageNo")!.Values[0] = BitConverter.GetBytes(uint.Parse(us[1]));
            e.Position = pos;
            added.Add(e);
            Console.WriteLine($"record {e.Id} {e.UnitClass} (copy of {src.Id}) at {pos}, on navmesh {nav?.IsOnMesh(pos)}");
        }
        // 2. new FSM from the template
        var tarc = ArcArchive.Open(templateArc);
        var tEntry = tarc.Entries.First(x => x.Path.EndsWith(@"\fsm\emset01", StringComparison.OrdinalIgnoreCase));
        var fsm = RE5Editor.Core.Xfs.XfsDocument.Parse(tarc.Extract(tEntry));
        string fsmName = "axis_set00";
        fsm.Root.SetString("mFSMName", fsmName);
        var holder = fsm.Root.Descendants().First(o => o.Field("mpArray") is { } f && f.Values.Any(v => v is RE5Editor.Core.Xfs.XfsObject x && x.Field("mNo0") is not null));
        var refs = holder.Require("mpArray").Values;
        var tmpl = (RE5Editor.Core.Xfs.XfsObject)refs[0]!;
        refs.Clear();
        foreach (var e in added)
        {
            var n = tmpl.DeepClone();
            n.SetInteger("mType", 2);
            n.SetInteger("mNo0", int.Parse(e.GroupName[(e.GroupName.LastIndexOf("_em", StringComparison.OrdinalIgnoreCase) + 3)..]));
            n.SetInteger("mNo1", e.RecordIndex);
            refs.Add(n);
        }
        byte[] fsmBytes = fsm.Serialize();
        // 3. trigger box over the whole map
        var table = doc.AreaTables.First(t => t.Entry.Path.EndsWith($@"\{stageId}_fsm", StringComparison.OrdinalIgnoreCase));
        var list = ((RE5Editor.Core.Xfs.XfsObject)table.Document.Root.Require("mArray").Values[0]!).Require("mpArray").Values;
        var boxSrc = list.OfType<RE5Editor.Core.Xfs.XfsObject>().First(o => o.Descendants().Any(d => d.Field("Box.mSetPos0") is not null));
        var box = boxSrc.DeepClone();
        var all = doc.Entities.Select(x => x.Position).ToList();
        float x0 = all.Min(p => p.X) - 3000, x1 = all.Max(p => p.X) + 3000, z0 = all.Min(p => p.Z) - 3000, z1 = all.Max(p => p.Z) + 3000;
        float y0 = all.Min(p => p.Y) - 3000, h = all.Max(p => p.Y) - all.Min(p => p.Y) + 6000;
        var shape = box.Descendants().First(d => d.Field("Box.mSetPos0") is not null);
        shape.SetVector3("Box.mSetPos0", new(x0, y0, z1)); shape.SetVector3("Box.mSetPos1", new(x1, y0, z1));
        shape.SetVector3("Box.mSetPos2", new(x1, y0, z0)); shape.SetVector3("Box.mSetPos3", new(x0, y0, z0));
        shape.Require("Box.mPosY").Values[0] = BitConverter.GetBytes(y0);
        shape.Require("Box.mHeight").Values[0] = BitConverter.GetBytes(h);
        var names = box.Descendants().Where(d => d.Field("mFSMName") is not null).ToList();
        names[0].SetString("mFSMName", fsmName);
        list.Add(box);
        Console.WriteLine($"box over x {x0:F0}..{x1:F0}, z {z0:F0}..{z1:F0}, y {y0:F0}+{h:F0}; starts {fsmName} ({added.Count} refs); boot copied from '{boxSrc.Descendants().First(d => d.Field("mFSMName") is not null).GetString("mFSMName")}'");
        // 4. write the archive: changed resources replaced, the new FSM appended
        var changed = doc.Layouts.Concat(new[] { table }).Where(r => r.IsDirty).ToDictionary(r => r.Entry.Key, r => r.Document.Serialize());
        var entries = doc.Archive.Entries.Select(x => changed.TryGetValue(x.Key, out var b) ? ArcWriteEntry.Replace(x, b) : ArcWriteEntry.Preserve(doc.Archive, x)).ToList();
        var fsmType = doc.Fsms[0].Entry.TypeHash;
        entries.Add(new ArcWriteEntry { Path = $@"stage\{stageId}\soft\fsm\{fsmName}", TypeHash = fsmType, Flags = 2, Data = fsmBytes });
        string outArc = Path.Combine(outRoot, "nativePC_MT", "Image", "Archive", stageId + ".arc");
        Directory.CreateDirectory(Path.GetDirectoryName(outArc)!);
        File.WriteAllBytes(outArc, ArcWriter.Build(entries));
        // 5. re-read
        var check = StageDocument.Open(outArc, stageId);
        foreach (var e in added)
        {
            var e2 = check.Entities.First(x => x.Id == e.Id);
            Console.WriteLine($"reopened {e2.Id} {e2.UnitClass} tables {string.Join(",", e2.SpawnTables)}");
        }
        Console.WriteLine($"changed {string.Join(", ", changed.Keys)}; new {fsmName}; {check.Warnings.Count} warnings; wrote {outArc}");
        return 0;
    }

    /// <summary>Story map: per enemy layout file, whether it is loaded at map start (listed by an fsm\fix script), copyable, next index free.</summary>
    static int StoryDonorsDump(string arcPath, string stageId)
    {
        var doc = StageDocument.Open(arcPath, stageId);
        foreach (var g in doc.Entities.Where(e => e.Kind == EntityKind.Enemy).GroupBy(e => e.GroupName))
        {
            var e = g.First();
            Console.WriteLine($"{g.Key,-12} {g.Count(),3} copyable {g.Count(StageDocument.CanDuplicate),3} next index free {!doc.NextIndexClaimed(e)} classes {string.Join(",", g.Select(x => x.InfoClass).Distinct())}");
        }
        return 0;
    }

    /// <summary>
    /// Story map, editor path: adds enemies with AddEnemyCommand (own script + trigger box around each spot), then project
    /// round trip and ModBuilder. Spec: unit[:skin]@x,z;...  (y from the navmesh near the nearest enemy's height).
    /// </summary>
    static int StoryAdd(string arcPath, string stageId, string outRoot, string spec, string? boxSize)
    {
        GuardOutput(outRoot);
        string game = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(Path.Combine(game, "nativePC_MT", "Image", "Archive"));
        var doc = StageDocument.Open(arcPath, stageId);
        doc.ExternalTemplate = lib.Find;
        doc.StoryScriptTemplate = lib.StoryScript;
        doc.StoryLayoutTemplate = lib.StoryLayout;
        doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
        if (Environment.GetEnvironmentVariable("RE5_DONOR_FILE") is { } dn) doc.StoryDonorFileNumber = int.Parse(dn);
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var item in spec.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var at = item.Split('@'); var us = at[0].Split(':'); var xz = at[1].Split(',');
            var pos = new System.Numerics.Vector3(float.Parse(xz[0], ci), 0, float.Parse(xz[1], ci));
            pos.Y = doc.Entities.Where(e => e.Kind == EntityKind.Enemy).OrderBy(e => System.Numerics.Vector2.Distance(new(e.Position.X, e.Position.Z), new(pos.X, pos.Z))).FirstOrDefault()?.Position.Y ?? 0;
            if (doc.PlayerStarts?.Starts.OrderBy(p => System.Numerics.Vector2.Distance(new(p.Position.X, p.Position.Z), new(pos.X, pos.Z))).FirstOrDefault() is { } ps
                && System.Numerics.Vector2.Distance(new(ps.Position.X, ps.Position.Z), new(pos.X, pos.Z)) < 6000) pos.Y = ps.Position.Y;
            if (nav?.SurfaceNear(pos.X, pos.Z, pos.Y) is { } sy) pos.Y = sy;
            if (nav is not null && !nav.IsOnMesh(pos) && nav.NearestPoint(pos) is { } np) pos = np; // walkable spot nearest the asked one
            var cmd = RE5Editor.Core.Editing.AddEnemyCommand.Create(doc, "(root)", us[0], us.Length > 1 ? uint.Parse(us[1]) : RE5Editor.Core.Editing.AddEnemyCommand.RandomSkin, pos);
            cmd.Do();
            var e = cmd.Created!;
            Console.WriteLine($"  {e.Id,-36} {e.UnitClass,-7} at ({pos.X:F0},{pos.Y:F0},{pos.Z:F0}) on navmesh {nav?.IsOnMesh(pos)} script {string.Join(",", e.SpawnTables)}");
        }
        if (boxSize?.Split(',') is [var bw, var bd])
            foreach (var a in doc.StoryTriggers.ToList())
                new SetAreaBoxCommand(a, a.Center, new(float.Parse(bw, ci), float.Parse(bd, ci)), a.FloorY, a.Height).Do();
        foreach (var a in doc.StoryTriggers)
            Console.WriteLine($"  trigger {a.Fsms[0]}: centre ({a.Center.X:F0},{a.Center.Y:F0}) size {a.Size.X:F0} x {a.Size.Y:F0} floor {a.FloorY:F0} height {a.Height:F0}");
        var proj = new RE5Editor.Core.Project.EditorProject { StageId = stageId, SourceArchiveSha256 = doc.ArchiveSha256 };
        proj.CaptureFrom(doc);
        string pj = Path.Combine(Path.GetTempPath(), $"re5_storyadd_{Environment.ProcessId}.axis");
        proj.Save(pj);
        var doc2 = StageDocument.Open(arcPath, stageId);
        doc2.ExternalTemplate = lib.Find; doc2.StoryScriptTemplate = lib.StoryScript; doc2.StoryLayoutTemplate = lib.StoryLayout; doc2.StoryAreaScriptTemplate = lib.StoryAreaScript;
        var problems = RE5Editor.Core.Project.EditorProject.Load(pj).ApplyTo(doc2);
        File.Delete(pj);
        int same = doc.Entities.Where(e => e.IsAdded).Count(e => doc2.Entities.FirstOrDefault(x => x.Id == e.Id) is { } e2 && e2.UnitClass == e.UnitClass && e2.Position == e.Position && e2.SpawnTables.SequenceEqual(e.SpawnTables));
        Console.WriteLine($"Project round trip: {same} of {doc.Entities.Count(e => e.IsAdded)} identical, {problems.Count} problems {string.Join("; ", problems)}");
        var boxes1 = doc.StoryTriggers.Select(a => $"{a.Fsms[0]} {a.Center} {a.Size} {a.FloorY} {a.Height}").ToList();
        var boxes2 = doc2.StoryTriggers.Select(a => $"{a.Fsms[0]} {a.Center} {a.Size} {a.FloorY} {a.Height}").ToList();
        Console.WriteLine($"Trigger round trip: {(boxes1.SequenceEqual(boxes2) ? "identical" : "DIFFERENT " + string.Join(" | ", boxes2))}");
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.Write(string.Join("\n", result.Report.Split('\n').Where(l => l.Contains("[Added]") || l.Contains("[Modified]") || l.Contains("BUILD") || l.Contains("MISMATCH") || l.Contains("WARNING") || l.Contains("!=") || l.Contains("rror"))));
        Console.WriteLine();
        return result.Success ? 0 : 6;
    }

    /// <summary>
    /// Story maps: for each enemy layout file, the scripts (AI FSMs) that set its records, where each script lives
    /// (fix, em_add, emset, root), how the script is started (trigger boxes naming it, task/boot/detect/scene), and the
    /// path inside the script from its first state to the state that sets enemies (conditions as Property=value).
    /// </summary>
    static int StoryTriggersReport(string[] arcPaths)
    {
        foreach (var path in arcPaths)
        {
            StageDocument st;
            string id = System.Text.RegularExpressions.Regex.Match(Path.GetFileNameWithoutExtension(path), @"s\d{3}").Value;
            try { st = StageDocument.Open(path, id); } catch (Exception ex) { Console.WriteLine($"## {id}: not opened ({ex.Message})"); continue; }
            var enemies = st.Entities.Where(e => e.Kind == EntityKind.Enemy && e.Variant == "(root)").ToList();
            var starts = st.PlayerStarts?.Starts.Select(x => x.Position).ToList() ?? [];
            Console.WriteLine($"## {id}  enemy files {enemies.Select(e => e.GroupName).Distinct().Count()}, records {enemies.Count}, scripts {st.Fsms.Count}, trigger tables {st.AreaTables.Count}, starts {starts.Count}");
            foreach (var g in enemies.GroupBy(e => e.GroupName).OrderBy(g => g.Key))
            {
                float dist = starts.Count == 0 ? float.NaN : g.Min(e => starts.Min(sp => System.Numerics.Vector3.Distance(e.Position, sp)));
                Console.WriteLine($"  file {g.Key}: {g.Count()} records [{string.Join(",", g.GroupBy(e => e.UnitClass).Select(u => $"{u.Key}x{u.Count()}"))}] nearest to a start {dist / 100:F0} m, set by: {string.Join(", ", g.SelectMany(e => e.SpawnTables).Distinct())}");
            }
            // Boxes: FSM name -> box descriptions
            var boxes = new Dictionary<string, List<string>>();
            foreach (var t in st.AreaTables)
                foreach (var o in t.Document.Root.Descendants().Where(o => o.Field("Param") is not null && o.Field("Shape") is not null))
                {
                    var pr = o.Children("Param").FirstOrDefault();
                    string where = t.Entry.Path[(t.Entry.Path.LastIndexOf('\\') + 1)..];
                    var arg = o.Children("Arg").FirstOrDefault();
                    var viaList = arg?.Children("mFSMList").SelectMany(l => l.Descendants()).Select(d => d.GetString("mFSMName")).Where(n => !string.IsNullOrEmpty(n)).ToList() ?? [];
                    var viaOne = arg?.Children("mFSM").Select(d => d.GetString("mFSMName")).Where(n => !string.IsNullOrEmpty(n)).ToList() ?? [];
                    string desc = $"box in {where} (task {pr?.GetInteger("mTaskType")} boot {pr?.GetInteger("mBootType")} detect {pr?.GetInteger("mDetectAttr")} sce {pr?.GetInteger("mSceNo")})";
                    foreach (var n in viaList) (boxes.TryGetValue(n!, out var l) ? l : boxes[n!] = []).Add(desc + " list");
                    foreach (var n in viaOne) (boxes.TryGetValue(n!, out var l) ? l : boxes[n!] = []).Add(desc + " single");
                }
            var allNames = st.Fsms.Select(f => f.Document.Root.GetString("mFSMName") ?? "").ToHashSet();
            foreach (var f in st.Fsms)
            {
                var refs = st.SpawnReferences.Where(r => r.Fsm == f && r.Type == 2).ToList();
                if (refs.Count == 0) continue;
                var root = f.Document.Root;
                string name = root.GetString("mFSMName") ?? "?";
                string rel = f.Entry.Path[(f.Entry.Path.IndexOf(@"\soft\", StringComparison.OrdinalIgnoreCase) + 6)..];
                string kind = rel.Contains(@"\fix\") ? "fix (always loaded)" : rel.Contains(@"\em_add\") ? "em_add (crowd group)" : rel.Contains(@"\emset\") ? "emset folder" : "fsm root";
                var states = root.Children("mStateList").ToDictionary(x => x.GetString("mStateName") ?? "", x => x);
                string init = root.GetString("mInitialStateName") ?? "";
                // Path from the first state to each state that sets enemies (BFS over transitions).
                string Cond(XfsObject c)
                {
                    var ps = c.Children("mParameterList").ToList();
                    string? prop = ps.Select(x => x.GetString("mPropertyName")).FirstOrDefault(x => !string.IsNullOrEmpty(x));
                    var k = ps.Select(x => x.GetInteger("mConstS32")).FirstOrDefault(x => x is not null);
                    return prop is not null ? $"{prop}={k}" : $"cond{c.GetInteger("mCondition")}";
                }
                var prev = new Dictionary<string, (string From, string Via)>();
                var q = new Queue<string>(); q.Enqueue(init); prev[init] = ("", "");
                while (q.Count > 0)
                {
                    var cur = q.Dequeue();
                    if (!states.TryGetValue(cur, out var so)) continue;
                    foreach (var tr in so.Children("mTransitionList"))
                    {
                        string dst = tr.GetString("mDestinationStateName") ?? "";
                        if (prev.ContainsKey(dst)) continue;
                        prev[dst] = (cur, string.Join("&", tr.Children("mConditionList").Select(Cond)));
                        q.Enqueue(dst);
                    }
                }
                var setStates = states.Where(kv => kv.Value.Children("mActionList").Any(a => (a.GetString("mActionName") ?? "").Contains("Set", StringComparison.OrdinalIgnoreCase)
                                                                                        || (a.GetString("mActionName") ?? "").Contains("Em", StringComparison.Ordinal))).Select(kv => kv.Key).ToList();
                string PathTo(string s0)
                {
                    if (!prev.ContainsKey(s0)) return "(unreachable from first state)";
                    var parts = new List<string>();
                    for (var c = s0; c != init && prev.TryGetValue(c, out var pv); c = pv.From) parts.Insert(0, $"--{pv.Via}--> {c}");
                    return init + " " + string.Join(" ", parts);
                }
                var initActs = states.TryGetValue(init, out var io) ? io.Children("mActionList").Select(a => a.GetString("mActionName")).ToList() : [];
                var group = root.Descendants().FirstOrDefault(d => d.Field("mKeepEmNum") is not null);
                string files = string.Join(", ", refs.GroupBy(r => r.No0).Select(gr => $"em{gr.Key:00}x{gr.Count()}"));
                Console.WriteLine($"  script {name} [{kind}] {rel}: lists {files}; {states.Count} states; first state '{init}' actions [{string.Join(",", initActs)}]");
                Console.WriteLine($"    started by: {(boxes.TryGetValue(name, out var bl) ? string.Join("; ", bl.Distinct()) : "no trigger box")}{(allNames.Contains(name) ? "" : " (name not unique?)")}");
                if (group is not null)
                    Console.WriteLine($"    crowd group: keep {group.GetInteger("mKeepEmNum")} add {group.GetInteger("mAddEmNum")} min {group.GetInteger("mMinEmNum")} random {group.Field("mIsRandom")?.Values.FirstOrDefault() is byte[] rb && rb.Length > 0 && rb[0] != 0}");
                foreach (var ss in setStates.Take(6))
                    Console.WriteLine($"    sets in '{ss}' [{string.Join(",", states[ss].Children("mActionList").Select(a => a.GetString("mActionName")))}]: {PathTo(ss)}");
            }
        }
        return 0;
    }

    /// <summary>All story maps: action names and condition kinds used by scripts that list enemies; which scripts are
    /// named by string fields of other scripts (started by another script).</summary>
    static int FsmActions(string[] arcPaths)
    {
        var acts = new Dictionary<string, int>(); var conds = new Dictionary<string, int>(); var startedBy = new Dictionary<string, int>();
        foreach (var path in arcPaths)
        {
            StageDocument st;
            string id = System.Text.RegularExpressions.Regex.Match(Path.GetFileNameWithoutExtension(path), @"s\d{3}").Value;
            try { st = StageDocument.Open(path, id); } catch { continue; }
            var names = st.Fsms.ToDictionary(f => f, f => f.Document.Root.GetString("mFSMName") ?? "");
            foreach (var f in st.Fsms.Where(f => st.SpawnReferences.Any(r => r.Fsm == f && r.Type == 2)))
            {
                foreach (var a in f.Document.Root.Descendants().Where(d => d.Field("mActionName") is not null))
                { var n = a.GetString("mActionName") ?? ""; acts[n] = acts.GetValueOrDefault(n) + 1; }
                foreach (var c in f.Document.Root.Descendants().Where(d => d.Field("mConditionName") is not null))
                {
                    var prop = c.Children("mParameterList").Select(x => x.GetString("mPropertyName")).FirstOrDefault(x => !string.IsNullOrEmpty(x));
                    var k = $"cond{c.GetInteger("mCondition")}{(prop is null ? "" : ":" + prop)}"; conds[k] = conds.GetValueOrDefault(k) + 1;
                }
                // Other scripts whose string fields name this one.
                string me = names[f];
                var by = st.Fsms.Where(o => o != f && o.Document.Root.Descendants().Any(d => d.Fields.Any(fl => fl.Values is [byte[] b] && b.Length > 0 && System.Text.Encoding.ASCII.GetString(b).TrimEnd('\0') == me))).Select(o => names[o]).ToList();
                if (by.Count > 0) { Console.WriteLine($"{id} {me} named by {string.Join(",", by)}"); }
            }
        }
        Console.WriteLine("ACTIONS " + string.Join(", ", acts.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
        Console.WriteLine("CONDITIONS " + string.Join(", ", conds.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
        return 0;
    }

    static int FsmStarts(string[] arcPaths)
    {
        foreach (var path in arcPaths)
        {
            var st = StageDocument.Open(path, Path.GetFileNameWithoutExtension(path));
            var booted = st.AreaTables.SelectMany(t => t.Document.Root.Descendants()).Where(o => o.Field("mFSMName") is not null)
                           .Select(o => o.GetString("mFSMName")).Where(n => !string.IsNullOrEmpty(n)).ToHashSet();
            foreach (var f in st.Fsms)
            {
                var root = f.Document.Root;
                string name = root.GetString("mFSMName") ?? "?", init = root.GetString("mInitialStateName") ?? "";
                var state = root.Children("mStateList").FirstOrDefault(s => s.GetString("mStateName") == init);
                var acts = state?.Children("mActionList").Select(a => a.GetString("mActionName")).ToList() ?? [];
                int trans = state?.Children("mTransitionList").Count() ?? 0;
                bool sets = root.Children("mFuncParamList").Any(p => p.Field("mSetList") is not null);
                if (!sets && !acts.Contains("EnemySet")) continue;
                Console.WriteLine($"{Path.GetFileNameWithoutExtension(path)} {f.Entry.Path[(f.Entry.Path.IndexOf(@"\fsm\") + 5)..],-30} name {name,-16} init {init}: [{string.Join(",", acts)}] {trans} transitions, boxed {booted.Contains(name)}");
            }
        }
        return 0;
    }

    static int NearStart(string arcPath)
    {
        var st = StageDocument.Open(arcPath, Path.GetFileNameWithoutExtension(arcPath));
        var starts = st.PlayerStarts?.Starts.Select(s => s.Position).ToList() ?? [];
        Console.WriteLine("starts: " + string.Join(" ", starts.Select(p => $"({p.X:F0},{p.Y:F0},{p.Z:F0})")));
        foreach (var f in st.Entities.Where(e => e.Kind == EntityKind.Enemy).GroupBy(e => e.GroupName).OrderBy(g => g.Key))
        {
            var c = f.Aggregate(System.Numerics.Vector3.Zero, (a, e) => a + e.Position) / f.Count();
            Console.WriteLine($"{f.Key,-12} {f.Count(),3} {string.Join(",", f.Select(e => e.UnitClass).Distinct()),-14} centre ({c.X:F0},{c.Y:F0},{c.Z:F0}) " +
                $"dist {string.Join("/", starts.Select(s => f.Min(e => System.Numerics.Vector3.Distance(e.Position, s)).ToString("F0")))} tables {string.Join(",", f.SelectMany(e => e.SpawnTables).Distinct())}");
        }
        return 0;
    }

    static int StoryDiag(string arcPath, string stageId, string outRoot)
    {
        GuardOutput(outRoot);
        string game = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(Path.Combine(game, "nativePC_MT", "Image", "Archive"));
        var doc = StageDocument.Open(arcPath, stageId);
        doc.ExternalTemplate = lib.Find;
        doc.StoryScriptTemplate = lib.StoryScript;
        doc.StoryLayoutTemplate = lib.StoryLayout;
        doc.StoryAreaScriptTemplate = lib.StoryAreaScript;
        var start = doc.PlayerStarts?.Starts.FirstOrDefault()?.Position ?? throw new InvalidOperationException("no player start");
        var g = doc.SpawnGroups.Select(g => (g, m: doc.StockEntities(g).ToList())).Where(x => x.m.Count >= 2)
                   .OrderBy(x => x.m.Min(e => System.Numerics.Vector3.Distance(e.Position, start))).First();
        Console.WriteLine($"group {g.g.FsmName}/{g.g.ParamName}, {g.m.Count} members");
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        System.Numerics.Vector3 Spot(float dx, float dz)
        {
            var t = start + new System.Numerics.Vector3(dx, 0, dz);
            if (nav?.SurfaceNear(t.X, t.Z, t.Y) is { } sy) t.Y = sy;
            return t;
        }
        var ordered = g.m.OrderBy(e => System.Numerics.Vector3.Distance(e.Position, start)).ToList();
        var a = ordered[0]; var b = ordered[1];
        doc.SetUnitClass(a, "uEm14"); a.Info.Field("mMontageNo")!.Values[0] = BitConverter.GetBytes(7u); a.Position = Spot(200, 0);
        doc.SetUnitClass(b, "uEm23"); b.Position = Spot(-200, 0);
        Console.WriteLine($"existing {a.Id} -> uEm14 skin 8 at {a.Position}; existing {b.Id} -> uEm23 at {b.Position}");
        foreach (var (u, skin, p) in new[] { ("uEm23", RE5Editor.Core.Editing.AddEnemyCommand.RandomSkin, Spot(0, 200)), ("uEm14", 7u, Spot(0, -200)) })
        {
            var cmd = RE5Editor.Core.Editing.AddEnemyCommand.Create(doc, "(root)", u, skin, p);
            cmd.Do();
            Console.WriteLine($"added {cmd.Created!.Id} {u} at {p}, tables {string.Join(",", cmd.Created.SpawnTables.Distinct())}");
        }
        var result = RE5Editor.Core.Build.ModBuilder.Build(doc, outRoot, p => p.Contains(Path.Combine("steamapps", "common"), StringComparison.OrdinalIgnoreCase));
        Console.WriteLine(result.Success ? "BUILD VERIFIED" : result.Report);
        return result.Success ? 0 : 6;
    }

    /// <summary>Per spawn group of a map: its members, where they stand on average, and how far that is from the first player start.</summary>
    static int GroupPlaces(string arcPath)
    {
        var st = StageDocument.Open(arcPath, Path.GetFileNameWithoutExtension(arcPath));
        var start = st.PlayerStarts?.Starts.FirstOrDefault()?.Position;
        Console.WriteLine($"player start {start}");
        foreach (var g in st.SpawnGroups)
        {
            var m = st.StockEntities(g).ToList();
            if (m.Count == 0) continue;
            var c = m.Aggregate(System.Numerics.Vector3.Zero, (a, e) => a + e.Position) / m.Count;
            Console.WriteLine($"{g.FsmName,-16} {g.ParamName,-16} {m.Count,3} enemies ({string.Join(",", m.Select(e => e.UnitClass).Distinct())}) files {string.Join(",", m.Select(e => e.GroupName).Distinct())} centre {c} dist {(start is { } s0 ? System.Numerics.Vector3.Distance(s0, c) : -1):F0}");
        }
        return 0;
    }

    static int SpawnRefs(string[] arcPaths)
    {
        foreach (var path in arcPaths)
        {
            var st = StageDocument.Open(path, Path.GetFileNameWithoutExtension(path));
            foreach (var v in st.Entities.Where(e => e.Kind == EntityKind.Enemy).GroupBy(e => e.Variant))
            {
                int none = v.Count(e => !e.SpawnTables.Any()), grouped = v.Count(st.InSpawnGroup);
                var by = v.SelectMany(e => e.SpawnTables.Distinct()).GroupBy(x => x).OrderByDescending(g => g.Count());
                Console.WriteLine($"{Path.GetFileNameWithoutExtension(path)} {(v.Key.Length == 0 ? "(root)" : v.Key)}: {v.Count()} enemies, {none} in no table, {grouped} in a spawn group; " +
                                  string.Join("  ", by.Select(g => $"{g.Key}×{g.Count()}")));
            }
        }
        return 0;
    }

    static int FieldScan(string field, string[] arcPaths)
    {
        var counts = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in arcPaths)
            foreach (var e in StageDocument.Open(path, Path.GetFileNameWithoutExtension(path)).Entities.Where(e => e.Kind == EntityKind.Enemy))
            {
                var f = e.Info.Field(field);
                string v = f is null ? "(none)" : string.Join(",", f.Values.Select(x => x is byte[] b ? RE5Editor.Core.Editing.FieldCatalog.Format(f.Def.Type, b) : x?.ToString() ?? "null"));
                var d = counts.TryGetValue(e.UnitClass, out var dd) ? dd : counts[e.UnitClass] = new(StringComparer.Ordinal);
                d[v] = d.GetValueOrDefault(v) + 1;
            }
        foreach (var (c, d) in counts) Console.WriteLine($"{c,-8} " + string.Join("  ", d.Select(kv => $"{kv.Key}×{kv.Value}")));
        return 0;
    }

    static int BuildCheck(string outDir, string[] arcPaths)
    {
        int failed = 0;
        foreach (var path in arcPaths)
        {
            string id = Path.GetFileNameWithoutExtension(path);
            var st = StageDocument.Open(path, id);
            foreach (var variant in new[] { "merce", "mercedc" })
            {
                // mercedc = Reunion data from sNNNSub.arc (built into a second archive)
                var e = st.Entities.FirstOrDefault(x => x.Variant == variant && x.Kind == EntityKind.Enemy);
                if (e is null) continue;
                e.Position += new System.Numerics.Vector3(10, 0, 0);
                var g = st.SpawnGroups.First(x => x.Variant == variant);
                new SetGroupFieldCommand([g], "mKeepEmNum", (long.Parse(g.Get("mKeepEmNum")!) + 1).ToString()).Do();
            }
            var r = RE5Editor.Core.Build.ModBuilder.Build(st, Path.Combine(outDir, id), p => p.Contains("steamapps", StringComparison.OrdinalIgnoreCase));
            var lines = r.Report.Split((char)10).Where(l => l.Contains("verified", StringComparison.OrdinalIgnoreCase) || l.StartsWith("MISMATCH") || l.Contains("BUILD")).Select(l => l.Trim());
            Console.WriteLine($"{id}: {(r.Success ? "OK" : "FAILED")}  {string.Join(" | ", lines)}  ({r.ModifiedEntries.Count} entries changed{(r.SubArchive is null ? "" : ", Sub archive built")})");
            if (!r.Success) Console.WriteLine(r.Report);
            if (!r.Success) failed++;
        }
        return failed == 0 ? 0 : 1;
    }

    static int SpawnGroups(string[] arcPaths)
    {
        var shapes = new Dictionary<string, int>();
        foreach (var path in arcPaths)
        {
            var st = StageDocument.Open(path, Path.GetFileNameWithoutExtension(path));
            foreach (var fsm in st.Fsms)
                foreach (var param in fsm.Document.Root.Children("mFuncParamList"))
                {
                    if (param.Field("mKeepEmNum") is null) continue;
                    var scalars = param.Fields.Where(f => f.Values.Count == 1 && f.Values[0] is not XfsObject && f.Def.Name != "mParamName")
                                              .Select(f => $"{f.Def.Name}={(f.Values[0] is byte[] fb ? RE5Editor.Core.Editing.FieldCatalog.Format(f.Def.Type, fb) : f.Values[0])}");
                    int stock = st.SpawnReferences.Count(r => r.Fsm == fsm && r.ParamName == param.GetString("mParamName"));
                    Console.WriteLine($"{fsm.Entry.Path} {param.GetString("mParamName")} [{param.Class.Hash:X8}] refs={stock} {string.Join(" ", scalars)}");
                    string shape = string.Join(",", param.Fields.Select(f => f.Def.Name));
                    shapes[shape] = shapes.GetValueOrDefault(shape) + 1;
                }
        }
        foreach (var sh in shapes) Console.WriteLine($"shape x{sh.Value}: {sh.Key}");
        return 0;
    }

    static int UnitScan(string[] arcPaths)
    {
        var lib = new UnitModelLibrary(Path.GetDirectoryName(Path.GetFullPath(arcPaths[0]))!);
        var classes = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in arcPaths)
            foreach (var e in StageDocument.Open(path, Path.GetFileNameWithoutExtension(path)).Entities)
                classes.Add(e.UnitClass);
        int missing = 0;
        foreach (var c in classes)
        {
            var m = lib.Get(c);
            if (m is null) { missing++; Console.WriteLine($"{c,-8} no model"); continue; }
            var g = m.Geometry;
            int texOk = 0, texMiss = 0;
            foreach (var t in g.SubMeshes.Select(s => s.BaseMap).Where(t => t is not null).Distinct())
                if (m.Textures(t!) is not null) texOk++; else texMiss++;
            var size = g.BoundsMax - g.BoundsMin;
            Console.WriteLine($"{c,-8} {m.ModelPath,-34} {g.Triangles.Length / 3,7:N0} tris  size {size.X:F0}x{size.Y:F0}x{size.Z:F0}  textures {texOk} ok / {texMiss} missing");
        }
        foreach (var l in lib.Log) Console.WriteLine("  " + l);
        return missing == 0 ? 0 : 1;
    }

    static int TexScan(string[] arcPaths)
    {
        var formats = new Dictionary<string, int>(); int ok = 0, fail = 0;
        foreach (var path in arcPaths)
        {
            var arc = ArcArchive.Open(path);
            foreach (var e in arc.Entries.Where(e => e.TypeHash == ResourceTypes.Texture))
            {
                byte[] d = arc.Extract(e);
                try
                {
                    var t = TexFile.Parse(d);
                    string key = $"{t.FourCC} images={t.ImageCount}";
                    formats[key] = formats.GetValueOrDefault(key) + 1;
                    ok++;
                }
                catch (InvalidDataException ex) { fail++; if (fail <= 10) Console.WriteLine($"FAIL {e.Path}: {ex.Message} {Convert.ToHexString(d, 0, Math.Min(32, d.Length))}"); }
            }
        }
        foreach (var f in formats.OrderByDescending(f => f.Value)) Console.WriteLine($"  {f.Value,6} {f.Key}");
        Console.WriteLine($"parsed {ok}, failed {fail}");
        return fail == 0 ? 0 : 1;
    }

    static float? GroundBelow(List<MeshGeometry> meshes, System.Numerics.Vector3 p)
    {
        float best = float.MaxValue; float? hitY = null;
        var o = p + new System.Numerics.Vector3(0, 100, 0);
        foreach (var m in meshes)
            for (int t = 0; t < m.Triangles.Length; t += 3)
            {
                var a = m.Positions[m.Triangles[t]]; var b = m.Positions[m.Triangles[t + 1]]; var c = m.Positions[m.Triangles[t + 2]];
                // Barycentric test in XZ, then height at the point.
                float d = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
                if (MathF.Abs(d) < 1e-6f) continue;
                float l1 = ((b.Z - c.Z) * (o.X - c.X) + (c.X - b.X) * (o.Z - c.Z)) / d;
                float l2 = ((c.Z - a.Z) * (o.X - c.X) + (a.X - c.X) * (o.Z - c.Z)) / d;
                float l3 = 1 - l1 - l2;
                if (l1 < 0 || l2 < 0 || l3 < 0) continue;
                float y = l1 * a.Y + l2 * b.Y + l3 * c.Y;
                if (y <= o.Y && o.Y - y < best) { best = o.Y - y; hitY = y; }
            }
        return hitY;
    }

    /// <summary>Every story (non-Mercenaries) stage: does it open, what it holds, does geometry load, and does a one-enemy move build and verify.</summary>
    static int StoryScan(string archiveDir, string outDir)
    {
        int failed = 0;
        foreach (var path in Directory.GetFiles(archiveDir, "s*.arc").Where(f => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileNameWithoutExtension(f), @"^s[1-8]\d\d$") && !Path.GetFileName(f).StartsWith("s4")).Order())
        {
            string id = Path.GetFileNameWithoutExtension(path);
            try
            {
                var sw = Stopwatch.StartNew();
                var st = StageDocument.Open(path, id);
                var meshes = st.LoadGeometry();
                string kinds = string.Join(" ", st.Entities.GroupBy(e => e.Kind).Select(g => $"{g.Key}={g.Count()}"));
                string variants = string.Join(",", st.Entities.Select(e => e.Variant).Distinct());
                var en = st.Entities.FirstOrDefault(x => x.Kind == EntityKind.Enemy) ?? st.Entities.FirstOrDefault();
                string build = "no entities";
                if (en is not null)
                {
                    en.Position += new System.Numerics.Vector3(10, 0, 0);
                    var r = RE5Editor.Core.Build.ModBuilder.Build(st, Path.Combine(outDir, id), p => p.Contains("steamapps", StringComparison.OrdinalIgnoreCase));
                    build = r.Success ? $"BUILD OK ({r.ModifiedEntries.Count} changed)" : "BUILD FAILED";
                    if (!r.Success) failed++;
                    try { Directory.Delete(Path.Combine(outDir, id), true); } catch (IOException) { }
                }
                Console.WriteLine($"{id}: {st.Layouts.Count} layouts, {kinds}, variants {variants}, {st.SpawnGroups.Count} groups, {meshes.Count} models/{meshes.Sum(m => m.Triangles.Length / 3):N0} tris, {st.Warnings.Count} warnings, {build}, {sw.ElapsedMilliseconds} ms");
            }
            catch (Exception ex) { failed++; Console.WriteLine($"{id}: FAILED TO OPEN {ex.GetType().Name}: {ex.Message}"); }
        }
        return failed == 0 ? 0 : 1;
    }

    /// <summary>In-game test M25: every enemy of the story maps sNxx gets health 1; the built maps go into one mod package.</summary>
    static int StoryHealthPack(string archiveDir, string outDir, string zipPath, string prefix)
    {
        var archives = new List<(string Name, string Path)>();
        foreach (var path in Directory.GetFiles(archiveDir, prefix + "??.arc").Order())
        {
            string id = Path.GetFileNameWithoutExtension(path);
            if (!System.Text.RegularExpressions.Regex.IsMatch(id, @"^s\d{3}$") || new FileInfo(path).Length < 1024) continue;
            var st = StageDocument.Open(path, id);
            var enemies = st.Entities.Where(e => e.Kind == EntityKind.Enemy && e.Info.GetInteger("mLife") is not null).ToArray();
            if (enemies.Length == 0) { Console.WriteLine($"{id}: no enemies"); continue; }
            new SetFieldCommand(enemies, "mLife", "1").Do();
            var r = RE5Editor.Core.Build.ModBuilder.Build(st, Path.Combine(outDir, id), p => p.Contains("steamapps", StringComparison.OrdinalIgnoreCase));
            Console.WriteLine($"{id}: {enemies.Length} enemies at health 1, {(r.Success ? "BUILD VERIFIED" : "BUILD FAILED")}, {r.ModifiedEntries.Count} entries changed");
            if (!r.Success) { Console.WriteLine(r.Report); return 1; }
            archives.Add((id + ".arc", r.OutputArchive));
        }
        RE5Editor.Core.Game.ModPackage.Write(zipPath, new RE5Editor.Core.Game.ModInfo($"M25 story test: one-hit enemies ({prefix}xx)", "Every enemy in these story maps has 1 health.", "Resident Evil 5 The World test", "1.0", "Stages"),
            archives, null, "In-game test M25. Install with Resident Evil 5 The World: Build > Install a Mod Package. Restore with Build > Restore Original Game.\n");
        Console.WriteLine($"package {zipPath}: {archives.Count} maps, {new FileInfo(zipPath).Length / 1048576.0:F1} MB");
        return 0;
    }

    /// <summary>Every story cutscene's camera: shots, length, where it starts and ends, and the nearest player start to each end.</summary>
    static int CutsceneScan(string archiveDir)
    {
        string core = Path.Combine(archiveDir, PlayerStartSet.ArchiveName);
        var ids = Directory.GetFiles(Path.Combine(archiveDir, "event"), "ev*.arc").Select(f => "s" + Path.GetFileName(f)[2..5]).Distinct().Order();
        int total = 0;
        foreach (var id in ids)
        {
            var problems = new List<string>();
            var cs = Cutscene.ForStage(archiveDir, id, problems);
            var starts = File.Exists(core) ? PlayerStartSet.Load(core, id)?.Starts.ToList() ?? [] : [];
            foreach (var c in cs)
            {
                total++;
                var near = starts.OrderBy(s => System.Numerics.Vector3.Distance(s.Position, c.End)).FirstOrDefault();
                string land = near is null ? "no start points" : $"nearest start {near.Index + 1} at {System.Numerics.Vector3.Distance(near.Position, c.End):0}";
                Console.WriteLine($"{c.Name,-10} {c.Shots.Count,3} shots {c.Frames / 30.0,6:0.0}s  start ({c.Start.X:0}, {c.Start.Y:0}, {c.Start.Z:0})  end ({c.End.X:0}, {c.End.Y:0}, {c.End.Z:0})  {land}");
            }
            foreach (var p in problems) Console.WriteLine($"{id}: {p}");
        }
        Console.WriteLine($"{total} cutscenes");
        return 0;
    }

    /// <summary>Stage models by floor area, with their base textures: finds water planes, domes and other backdrops.</summary>
    static int ModelSizes(string arc, string id)
    {
        var st = StageDocument.Open(arc, id);
        var meshes = st.LoadGeometry();
        foreach (var x in st.ExcludedModels) Console.WriteLine("excluded: " + x);
        foreach (var m in meshes.OrderByDescending(m => (m.BoundsMax.X - m.BoundsMin.X) * (m.BoundsMax.Z - m.BoundsMin.Z)).Take(15))
        {
            var sz = m.BoundsMax - m.BoundsMin;
            Console.WriteLine($"{m.Name,-28} {sz.X,9:0} x {sz.Y,7:0} x {sz.Z,9:0}  y {m.BoundsMin.Y,8:0}..{m.BoundsMax.Y,8:0}  {m.Triangles.Length / 3,7} tris  " +
                string.Join(" ", m.SubMeshes.Select(s => s.BaseMap?[(s.BaseMap.LastIndexOf('\\') + 1)..]).Distinct()));
        }
        return 0;
    }

    /// <summary>Mod workspace check: chapter 1 enemy health ×2 plus one moved enemy on s400, saved, reloaded, built, verified, packaged.</summary>
    static int WorkspaceTest(string gameRoot, string outDir)
    {
        if (!RE5Editor.Core.Game.GameInstall.TryOpen(gameRoot, out var game, out var err)) { Console.WriteLine(err); return 1; }
        var ws = new RE5Editor.Core.Project.ModWorkspace { Name = "Workspace test" };
        var ch1 = RE5Editor.Core.Game.StoryCatalog.Maps.Where(m => m.Group == "Chapter 1").Select(m => m.Id).ToList();
        foreach (var l in ws.ApplyToMaps(game!, ch1, "test", st => RE5Editor.Core.Project.ModWorkspace.ScaleEnemyHealth(st, 2))) Console.WriteLine("  " + l);
        var s400 = ws.OpenMap(game!, "s400", out _);
        var e = s400.Entities.First(x => x.Kind == EntityKind.Enemy && x.Variant == "merce");
        e.Position += new System.Numerics.Vector3(50, 0, 0);
        ws.Capture(s400, "test", game);
        Directory.CreateDirectory(outDir);
        string file = Path.Combine(outDir, "test.re5mod");
        ws.Save(file);
        var back = RE5Editor.Core.Project.ModWorkspace.Load(file);
        Console.WriteLine($"saved and reloaded: {back.Maps.Count} maps ({string.Join(" ", back.Maps.Keys)}), {new FileInfo(file).Length / 1024} KB");
        // Reopen s114 through the reloaded workspace: health must be twice the game's.
        var orig = StageDocument.Open(game!.StageArchive("s114"), "s114");
        var mod = back.OpenMap(game, "s114", out var problems);
        var pairs = orig.Entities.Where(x => x.Kind == EntityKind.Enemy && x.Info.GetInteger("mLife") is > 0).Select(x => (x.Info.GetInteger("mLife")!.Value, mod.Entities.First(y => y.Id == x.Id).Info.GetInteger("mLife")!.Value)).ToList();
        Console.WriteLine($"s114 reopened: {pairs.Count(p => p.Item2 == Math.Max(1, p.Item1 * 2))}/{pairs.Count} enemies at double health, {problems.Count} problems");
        var (arcs, report, ok) = back.BuildAll(game, Path.Combine(outDir, "build"));
        foreach (var r in report) Console.WriteLine("  " + r.Split('\n')[0]);
        Console.WriteLine($"build all: {(ok ? "VERIFIED" : "FAILED")}, {arcs.Count} archives");
        if (!ok) return 1;
        string zip = Path.Combine(outDir, "test.zip");
        RE5Editor.Core.Game.ModPackage.Write(zip, new RE5Editor.Core.Game.ModInfo(back.Name, "", "", "1.0", "Stages"), arcs, null, "test");
        Console.WriteLine($"package: {RE5Editor.Core.Game.ModPackage.ArchivesIn(zip).Count} archives, {new FileInfo(zip).Length / 1048576.0:F0} MB");
        return 0;
    }

    static int StoryUnits(string archiveDir)
    {
        foreach (var path in Directory.GetFiles(archiveDir, "s*.arc").Where(f => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileNameWithoutExtension(f), @"^s[1-8]\d\d$") && new FileInfo(f).Length > 1024).Order())
        {
            string id = Path.GetFileNameWithoutExtension(path);
            var st = StageDocument.Open(path, id);
            var u = st.Entities.Where(e => e.Kind == EntityKind.Enemy).GroupBy(e => e.UnitClass).OrderByDescending(g => g.Count())
                .Select(g => $"{RE5Editor.Core.Analysis.EnemyCatalog.NameOf(g.Key) ?? g.Key}x{g.Count()}");
            var o = st.Entities.Where(e => e.Kind == EntityKind.Object).Select(e => e.UnitClass).Distinct().Where(c => c.Length > 8);
            Console.WriteLine($"{id}: {string.Join(", ", u)} | {string.Join(" ", o)}");
        }
        return 0;
    }

    /// <summary>Placements on story maps that have no model of their own (drawn as markers), by type and kind.</summary>
    static int MarkerScan(string archiveDir, bool fallback)
    {
        int helpers = 0;
        var lib = new UnitModelLibrary(archiveDir);
        var missing = new Dictionary<string, (EntityKind Kind, int N, SortedSet<string> Maps)>();
        int total = 0, modelled = 0;
        foreach (var path in Directory.GetFiles(archiveDir, "s*.arc").Where(f => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileNameWithoutExtension(f), @"^s[1-8]\d\d$") && new FileInfo(f).Length > 1024).Order())
        {
            string id = Path.GetFileNameWithoutExtension(path);
            StageDocument st;
            try { st = StageDocument.Open(path, id); } catch (Exception ex) when (ex is IOException or InvalidDataException or XfsFormatException or ArcFormatException) { continue; }
            foreach (var e in st.Entities)
            {
                total++;
                if (lib.Get(e.UnitClass) is not null) { modelled++; continue; }
                if (fallback && lib.GetForCatalog(e.UnitClass) is not null) { modelled++; continue; }
                if (fallback && !lib.HasAnyModel(e.UnitClass) && e.Kind != EntityKind.Enemy) { helpers++; continue; }
                var k = missing.TryGetValue(e.UnitClass, out var v) ? v : (e.Kind, 0, new SortedSet<string>());
                k.Item3.Add(id); missing[e.UnitClass] = (k.Item1, k.Item2 + 1, k.Item3);
            }
        }
        Console.WriteLine($"{total} placements, {modelled} with a model, {helpers} invisible helpers, {total - modelled - helpers} markers");
        foreach (var (u, v) in missing.OrderByDescending(x => x.Value.N))
            Console.WriteLine($"{u,-22} {v.Kind,-7} {v.N,5}  {string.Join(" ", v.Maps.Take(8))}{(v.Maps.Count > 8 ? " …" : "")}  [{(File.Exists(Path.Combine(archiveDir, u + ".arc")) ? "arc: " + string.Join(";", lib.Log.Where(l => l.StartsWith(u + ":")).Take(1)) : "no arc")}]");
        return 0;
    }

    static int StageInfo(string arcPath, string stageId)
    {
        var sw = Stopwatch.StartNew();
        var doc = StageDocument.Open(arcPath, stageId);
        Console.WriteLine($"{stageId}: sha256 {doc.ArchiveSha256}, {doc.Layouts.Count} layouts, {doc.Entities.Count} entities, {doc.SpawnReferences.Count} spawn refs");
        foreach (var g in doc.Entities.GroupBy(e => (e.Variant, e.Kind)))
            Console.WriteLine($"  {g.Key.Variant,-10} {g.Key.Kind,-7} {g.Count(),4}  " + string.Join(" ", g.GroupBy(e => e.UnitClass).Select(u => $"{u.Key}x{u.Count()}")));
        foreach (var e in doc.Entities.Where(e => e.Variant == "merce" && e.GroupName.EndsWith("em00")))
            Console.WriteLine($"    {e.DisplayName} pos {e.Position} yaw {e.Angle.Y:F3} start={e.SpawnsAtStart} refs={string.Join(";", e.References)}");
        var meshes = doc.LoadGeometry();
        Console.WriteLine($"geometry: {meshes.Count} models, {meshes.Sum(m => m.Positions.Length):N0} vertices, {meshes.Sum(m => m.Triangles.Length / 3):N0} triangles, {sw.ElapsedMilliseconds} ms");
        foreach (var w in doc.Warnings.Take(20)) Console.WriteLine($"warning: {w}");
        return 0;
    }

    static int XfsDump(string arcPath, string entryPath)
    {
        var arc = ArcArchive.Open(arcPath);
        var e = arc.Entries.FirstOrDefault(x => x.Path.Equals(entryPath, StringComparison.OrdinalIgnoreCase) && XfsDocument.IsXfs(arc.Extract(x)))
                ?? throw new InvalidOperationException($"No XFS entry named {entryPath}");
        var doc = XfsDocument.Parse(arc.Extract(e));
        var sb = new StringBuilder();
        Dump(sb, doc.Root, 0);
        Console.Write(sb);
        return 0;
    }

    static void Dump(StringBuilder sb, XfsObject o, int depth)
    {
        string ind = new(' ', depth * 2);
        sb.AppendLine($"{ind}<{o.Class.Hash:X8} #{o.SourceInstance}>");
        foreach (var f in o.Fields)
        {
            if (f.Def.Type is XfsType.Class or XfsType.ClassRef)
            {
                sb.AppendLine($"{ind}  {f.Def.Name} [{f.Values.Count}]");
                foreach (var v in f.Values)
                    if (v is XfsObject c) Dump(sb, c, depth + 2); else sb.AppendLine($"{ind}    null");
                continue;
            }
            string vals = string.Join(", ", f.Values.Select(v => Format(f.Def.Type, v)));
            sb.AppendLine($"{ind}  {f.Def.Name} = {(f.Values.Count == 1 ? vals : $"[{vals}]")}");
        }
    }

    static string Format(XfsType t, object? v)
    {
        if (v is XfsResourceRef r) return r.ToString();
        var b = (byte[])v!;
        return t switch
        {
            XfsType.String => "\"" + Encoding.Latin1.GetString(b) + "\"",
            XfsType.Bool => b[0] != 0 ? "true" : "false",
            XfsType.U8 => b[0].ToString(),
            XfsType.S8 => ((sbyte)b[0]).ToString(),
            XfsType.U16 => BitConverter.ToUInt16(b).ToString(),
            XfsType.S16 => BitConverter.ToInt16(b).ToString(),
            XfsType.U32 => BitConverter.ToUInt32(b).ToString(),
            XfsType.S32 => BitConverter.ToInt32(b).ToString(),
            XfsType.F32 => BitConverter.ToSingle(b).ToString("R"),
            XfsType.Vector3 or XfsType.Vector4 or XfsType.Quaternion =>
                $"({BitConverter.ToSingle(b, 0):R}, {BitConverter.ToSingle(b, 4):R}, {BitConverter.ToSingle(b, 8):R}, {BitConverter.ToSingle(b, 12):R})",
            _ => Convert.ToHexString(b),
        };
    }
}
