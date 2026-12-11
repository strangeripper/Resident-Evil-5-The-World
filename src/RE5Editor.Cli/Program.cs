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
                "add-test" when args.Length >= 5 => AddTest(args[1], args[2], args[3], args[4], args.Length > 5 ? args[5] : "merce"),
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
                     ?? doc.Entities.First(e => e.Variant == variant && e.SpawnsAtStart).Position;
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
    static int AddTest(string arcPath, string stageId, string outRoot, string spec, string variant)
    {
        GuardOutput(outRoot);
        string game = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        var lib = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(Path.Combine(game, "nativePC_MT", "Image", "Archive"));
        var doc = StageDocument.Open(arcPath, stageId);
        doc.ExternalTemplate = lib.Find;
        var nav = OverlayMesh.FromArchive(doc.Archive, _ => { }).FirstOrDefault(o => o.Kind == OverlayKind.Navigation) is { } nm ? new NavMeshQuery(nm) : null;
        var center = doc.PlayerStarts?.Starts.FirstOrDefault()?.Position
                     ?? doc.Entities.First(e => e.Variant == variant && e.SpawnsAtStart).Position;
        var items = spec.Split(',').Select(x => x.Split(':')).SelectMany(x => Enumerable.Repeat((Unit: x[0], Skin: int.Parse(x[1]) < 0 ? RE5Editor.Core.Editing.AddEnemyCommand.RandomSkin : uint.Parse(x[1])), int.Parse(x[2]))).ToList();
        for (int i = 0; i < items.Count; i++)
        {
            double a = 2 * Math.PI * i / items.Count;
            float r = 350 + 150 * (i % 2);
            var t = center + new System.Numerics.Vector3((float)(r * Math.Cos(a)), 0, (float)(r * Math.Sin(a)));
            for (int k = 0; k < 12 && nav is not null && !nav.IsOnMesh(t); k++) t = center + (t - center) * 0.85f;
            if (nav?.SurfaceNear(t.X, t.Z, t.Y) is { } sy) t.Y = sy;
            if (nav is not null && !nav.IsOnMesh(t)) { Console.WriteLine($"  skip {items[i].Unit} at {t}: off navmesh"); continue; }
            var cmd = RE5Editor.Core.Editing.AddEnemyCommand.Create(doc, variant, items[i].Unit, items[i].Skin, t);
            cmd.Do();
            var e = cmd.Created!;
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

    /// <summary>In-game test M17: props (types from any map, through the Prop Catalogue command) in a ring around player start 1; "unit*N" = a row of N.</summary>
    static int PropAddTest(string arcPath, string stageId, string outRoot, string[] specs, string variant)
    {
        GuardOutput(outRoot);
        var doc = StageDocument.Open(arcPath, stageId);
        var tl = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(Path.GetDirectoryName(Path.GetFullPath(arcPath))!);
        var game = Environment.GetEnvironmentVariable("RE5_ARCHIVE_DIR");
        if (game is not null) tl = new RE5Editor.Core.Analysis.EnemyTemplateLibrary(game);
        doc.ExternalTemplate = tl.Find;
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
