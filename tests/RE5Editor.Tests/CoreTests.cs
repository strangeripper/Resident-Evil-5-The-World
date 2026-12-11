using System.Numerics;
using RE5Editor.Core.Arc;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Integrity;
using RE5Editor.Core.Project;
using RE5Editor.Core.Stage;
using RE5Editor.Core.Validation;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Tests;

public class HashTests
{
    [Theory]
    [InlineData("rTexture", 0x241F5DEBu)]
    [InlineData("rModel", 0x58A15856u)]
    [InlineData("rLayout", 0x15302EF4u)]
    [InlineData("rAIFSM", 0x66B45610u)]
    public void TypeHashMatchesGameValues(string name, uint expected) => Assert.Equal(expected, MtHash.TypeHash(name));
}

public class ArcTests
{
    private static byte[] Sample() => ArcWriter.Build(
    [
        new ArcWriteEntry { Path = @"stage\s999\a", TypeHash = ResourceTypes.Layout, Data = new byte[] { 1, 2, 3, 4 } },
        new ArcWriteEntry { Path = @"stage\s999\b", TypeHash = ResourceTypes.Model, Data = new byte[1000] },
        new ArcWriteEntry { Path = @"stage\s999\a", TypeHash = ResourceTypes.Texture, Data = "hello"u8.ToArray() },
    ]);

    [Fact]
    public void WriteThenReadRoundTrips()
    {
        var arc = ArcArchive.Parse(Sample());
        Assert.Equal(7, arc.Version);
        Assert.Equal(3, arc.Entries.Count);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, arc.Extract(arc.Entries[0]));
        Assert.Equal(1000, arc.Extract(arc.Entries[1]).Length);
        Assert.Equal("hello"u8.ToArray(), arc.Extract(arc.Find(@"stage\s999\a", ResourceTypes.Texture)!));
        Assert.All(arc.Entries, e => Assert.Equal(2u, e.Flags));
        Assert.Equal(0x8000u, arc.Entries[0].Offset);
    }

    [Fact]
    public void PreservingRebuildIsByteIdentical()
    {
        var bytes = Sample();
        var arc = ArcArchive.Parse(bytes);
        var rebuilt = ArcWriter.Build(arc.Entries.Select(e => ArcWriteEntry.Preserve(arc, e)).ToList());
        Assert.Equal(bytes, rebuilt);
    }

    [Fact]
    public void IntegrityReportsOnlyIntendedChange()
    {
        var bytes = Sample();
        var arc = ArcArchive.Parse(bytes);
        var list = arc.Entries.Select(e => e.Index == 1 ? ArcWriteEntry.Replace(e, new byte[1000].Select((_, i) => (byte)i).ToArray()) : ArcWriteEntry.Preserve(arc, e)).ToList();
        var report = ArcIntegrity.Compare(bytes, ArcWriter.Build(list));
        Assert.Equal(2, report.Count(EntryComparison.Identical));
        Assert.Equal(1, report.Count(EntryComparison.Modified));
        Assert.True(report.OnlyExpectedChanges(new HashSet<string> { arc.Entries[1].Key }));
        Assert.False(report.OnlyExpectedChanges(new HashSet<string>()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(20)]
    public void TruncatedArchivesAreRejected(int length)
    {
        var bytes = Sample()[..length];
        Assert.Throws<ArcFormatException>(() => ArcArchive.Parse(bytes));
    }

    [Fact]
    public void PayloadOutOfRangeIsRejected()
    {
        var bytes = Sample();
        Fixtures.PutU32(bytes, 8 + 76, 0x7FFFFFF0); // first entry offset
        Assert.Throws<ArcFormatException>(() => ArcArchive.Parse(bytes));
    }

    [Fact]
    public void CorruptCompressedDataIsDetected()
    {
        var bytes = Sample();
        var arc = ArcArchive.Parse(bytes);
        int off = (int)arc.Entries[1].Offset;
        for (int i = 2; i < arc.Entries[1].CompressedSize; i++) bytes[off + i] ^= 0x5A;
        var bad = ArcArchive.Parse(bytes);
        Assert.ThrowsAny<Exception>(() => bad.Extract(bad.Entries[1]));
    }

    [Theory]
    [InlineData(@"..\evil")]
    [InlineData(@"stage\..\..\evil")]
    [InlineData(@"C:\evil")]
    public void UnsafeExtractionPathsAreRejected(string path) =>
        Assert.Throws<InvalidOperationException>(() => SafePaths.Resolve(Path.GetTempPath(), path));

    [Fact]
    public void SafeExtractionPathResolvesInsideRoot()
    {
        string root = Path.Combine(Path.GetTempPath(), "re5root");
        Assert.StartsWith(Path.GetFullPath(root), SafePaths.Resolve(root, @"stage\s400\soft\x"));
    }

    [Fact]
    public void WriterRejectsInvalidPaths() =>
        Assert.Throws<ArcFormatException>(() => ArcWriter.Build([new ArcWriteEntry { Path = new string('a', 64), TypeHash = 1, Data = new byte[1] }]));
}

public class XfsTests
{
    [Fact]
    public void ParsesAndReserializesIdentically()
    {
        var bytes = Fixtures.LayoutXfs(("uEm10", 1, 2, 3, 0.5f, 800), ("uEm11", -4, 5, 6, -1f, 700));
        var doc = XfsDocument.Parse(bytes);
        Assert.Equal(bytes, doc.Serialize());
        var recs = doc.Root.Require("mSetInfos").Values.Cast<XfsObject>().ToList();
        Assert.Equal(2, recs.Count);
        Assert.Equal("uEm11", recs[1].GetString("mUnitClass"));
        var info = recs[1].Children("mpInfo").Single();
        Assert.Equal(new Vector3(-4, 5, 6), info.GetVector3("mPosition"));
        Assert.Equal(700, info.GetInteger("mLife"));
    }

    [Fact]
    public void EditingPositionChangesOnlyThoseBytes()
    {
        var bytes = Fixtures.LayoutXfs(("uEm10", 1, 2, 3, 0, 800));
        var doc = XfsDocument.Parse(bytes);
        var info = doc.Root.Require("mSetInfos").Values.Cast<XfsObject>().Single().Children("mpInfo").Single();
        info.SetVector3("mPosition", new Vector3(10, 20, 30));
        var outBytes = doc.Serialize();
        Assert.Equal(bytes.Length, outBytes.Length);
        int diff = bytes.Zip(outBytes).Count(p => p.First != p.Second);
        Assert.InRange(diff, 1, 12);
        Assert.Equal(new Vector3(10, 20, 30), XfsDocument.Parse(outBytes).Root.Descendants().Last().GetVector3("mPosition"));
    }

    [Fact]
    public void StringLengthChangeRecomputesObjectSizes()
    {
        var bytes = Fixtures.LayoutXfs(("uEm10", 1, 2, 3, 0, 800));
        var doc = XfsDocument.Parse(bytes);
        doc.Root.Require("mSetInfos").Values.Cast<XfsObject>().Single().SetString("mUnitClass", "uEm10Longer");
        var round = XfsDocument.Parse(doc.Serialize());
        Assert.Equal("uEm10Longer", round.Root.Descendants().ElementAt(1).GetString("mUnitClass"));
    }

    [Fact]
    public void DuplicatedRecordIsRenumbered()
    {
        var doc = XfsDocument.Parse(Fixtures.LayoutXfs(("uEm10", 1, 2, 3, 0, 800)));
        var list = doc.Root.Require("mSetInfos").Values;
        list.Add(((XfsObject)list[0]!).DeepClone());
        var round = XfsDocument.Parse(doc.Serialize());
        Assert.Equal(Enumerable.Range(0, 5), round.Root.Descendants().Select(o => o.SourceInstance));
    }

    [Fact]
    public void TruncatedDataIsRejected()
    {
        var bytes = Fixtures.LayoutXfs(("uEm10", 1, 2, 3, 0, 800));
        Assert.Throws<XfsFormatException>(() => XfsDocument.Parse(bytes[..^5]));
    }

    [Fact]
    public void WrongDeclaredSizeIsRejected()
    {
        var bytes = Fixtures.LayoutXfs(("uEm10", 1, 2, 3, 0, 800));
        var doc = XfsDocument.Parse(bytes);
        int rootOff = doc.Root.SourceOffset;
        Fixtures.PutU32(bytes, rootOff + 4, 3);
        Assert.Throws<XfsFormatException>(() => XfsDocument.Parse(bytes));
    }

    [Fact]
    public void TrailingBytesAreRejected()
    {
        var bytes = Fixtures.LayoutXfs(("uEm10", 1, 2, 3, 0, 800)).Concat(new byte[] { 0 }).ToArray();
        Assert.Throws<XfsFormatException>(() => XfsDocument.Parse(bytes));
    }
}

public class StageTests
{
    internal static StageDocument SyntheticStage(string dir)
    {
        var arcBytes = ArcWriter.Build(
        [
            new ArcWriteEntry { Path = @"stage\s999\soft\merce\s999_em00", TypeHash = ResourceTypes.Layout,
                Data = Fixtures.LayoutXfs(("uEm10", 100, 50, 200, 0.25f, 800), ("uEm62", -100, 0, 0, 0, 1)) },
            new ArcWriteEntry { Path = @"stage\s999\other", TypeHash = 0x12345678, Data = new byte[] { 9, 9, 9 } },
            new ArcWriteEntry { Path = @"stage\s999\soft\merce\fsm\fix\StartEmSet", TypeHash = ResourceTypes.AiFsm,
                Data = Fixtures.SpawnFsmXfs("s0000_p0000", (0, 0), (0, 1)) },
            new ArcWriteEntry { Path = @"stage\s999\soft\merce\s999_Item", TypeHash = ResourceTypes.Layout,
                Data = Fixtures.ItemXfs(("uWp06", 5, 6, 7, 262), ("uIt0301", 8, 9, 10, 769)) },
        ]);
        string path = Path.Combine(dir, "s999.arc");
        File.WriteAllBytes(path, arcBytes);
        return StageDocument.Open(path, "s999");
    }

    [Fact]
    public void EntitiesHaveStableIdentitiesAndTransforms()
    {
        using var tmp = new TempDir();
        var stage = SyntheticStage(tmp.Path);
        Assert.Equal(4, stage.Entities.Count);
        var e = stage.Entities[0];
        Assert.Equal(@"stage\s999\soft\merce\s999_em00#0", e.Id);
        Assert.Equal(EntityKind.Enemy, e.Kind);
        Assert.Equal("merce", e.Variant);
        Assert.Equal(new Vector3(100, 50, 200), e.Position);
        Assert.Equal(0.25f, e.Angle.Y);
        Assert.False(e.IsModified);
        Assert.Equal(StageDocument.Open(Path.Combine(tmp.Path, "s999.arc"), "s999").Entities[0].Id, e.Id);
    }

    [Fact]
    public void UndoRedoRestoresExactValues()
    {
        using var tmp = new TempDir();
        var stage = SyntheticStage(tmp.Path);
        var e = stage.Entities[0];
        var stack = new CommandStack();
        var before = SetTransformCommand.Capture(e);
        stack.Execute(new SetTransformCommand("move", [e], [before], [new EntityTransform(new Vector3(1, 2, 3), new Vector3(0, 1, 0))]));
        Assert.True(e.IsModified);
        Assert.True(stack.IsDirty);
        stack.Undo();
        Assert.Equal(before.Position, e.Position);
        Assert.Equal(before.Angle, e.Angle);
        Assert.False(e.IsModified);
        Assert.False(e.Resource.IsDirty);
        stack.Redo();
        Assert.Equal(new Vector3(1, 2, 3), e.Position);
        stack.MarkSaved();
        Assert.False(stack.IsDirty);
    }

    [Fact]
    public void NonFiniteTransformsAreRefused()
    {
        using var tmp = new TempDir();
        var e = SyntheticStage(tmp.Path).Entities[0];
        Assert.Throws<ArgumentException>(() => new SetTransformCommand("bad", [e], [SetTransformCommand.Capture(e)],
            [new EntityTransform(new Vector3(float.NaN, 0, 0), Vector3.Zero)]));
    }

    [Fact]
    public void ProjectSaveReopenReappliesChanges()
    {
        using var tmp = new TempDir();
        var stage = SyntheticStage(tmp.Path);
        stage.Entities[1].Position = new Vector3(7, 8, 9);
        var proj = new EditorProject { StageId = "s999", SourceArchiveSha256 = stage.ArchiveSha256 };
        proj.CaptureFrom(stage);
        string path = Path.Combine(tmp.Path, "p.re5proj");
        proj.Save(path);

        var fresh = StageDocument.Open(Path.Combine(tmp.Path, "s999.arc"), "s999");
        var problems = EditorProject.Load(path).ApplyTo(fresh);
        Assert.Empty(problems);
        Assert.Equal(new Vector3(7, 8, 9), fresh.Entities[1].Position);
        Assert.False(fresh.Entities[0].IsModified);
    }

    [Fact]
    public void ProjectDetectsFingerprintMismatch()
    {
        using var tmp = new TempDir();
        var stage = SyntheticStage(tmp.Path);
        var proj = new EditorProject { StageId = "s999", SourceArchiveSha256 = new string('0', 64) };
        Assert.Contains(proj.ApplyTo(stage), p => p.Contains("fingerprint"));
    }

    [Fact]
    public void NewerProjectSchemaIsRejected() =>
        Assert.Throws<InvalidDataException>(() => EditorProject.Migrate(new EditorProject { SchemaVersion = 99 }));

    [Fact]
    public void BuildChangesOnlyEditedResourceAndVerifies()
    {
        using var tmp = new TempDir();
        var stage = SyntheticStage(tmp.Path);
        stage.Entities[0].Position = new Vector3(111, 50, 222);
        var result = RE5Editor.Core.Build.ModBuilder.Build(stage, Path.Combine(tmp.Path, "out"), _ => false);
        Assert.True(result.Success, result.Report);
        Assert.Single(result.ModifiedEntries);
        var rebuilt = StageDocument.Open(result.OutputArchive, "s999");
        Assert.Equal(new Vector3(111, 50, 222), rebuilt.Entities[0].Position);
        Assert.Equal(new Vector3(-100, 0, 0), rebuilt.Entities[1].Position);
        var report = ArcIntegrity.Compare(File.ReadAllBytes(stage.ArchivePath), File.ReadAllBytes(result.OutputArchive));
        Assert.Equal(3, report.Count(EntryComparison.Identical));
    }

    [Fact]
    public void BuildRefusesGameDirectory()
    {
        using var tmp = new TempDir();
        var stage = SyntheticStage(tmp.Path);
        Assert.Throws<InvalidOperationException>(() => RE5Editor.Core.Build.ModBuilder.Build(stage, tmp.Path, _ => true));
    }

    [Fact]
    public void ValidatorFlagsMovesOutsideBounds()
    {
        using var tmp = new TempDir();
        var stage = SyntheticStage(tmp.Path);
        stage.Entities[0].Position = new Vector3(99999, 0, 0);
        var d = Validator.Run(stage, (new Vector3(-1000), new Vector3(1000)));
        Assert.Contains(d, x => x.Code == "W001" && x.EntityId == stage.Entities[0].Id);
        Assert.DoesNotContain(d, x => x.Severity == Severity.Error);
    }
}

public class EncounterTests
{
    private static (StageDocument Stage, PlacedEntity Em0, PlacedEntity Em1, PlacedEntity Item) Open(TempDir tmp)
    {
        var stage = StageTests.SyntheticStage(tmp.Path);
        return (stage, stage.Entities[0], stage.Entities[1], stage.Entities.First(e => e.Kind == EntityKind.Item));
    }

    [Fact]
    public void SpawnTableLinksAndStartFlag()
    {
        using var tmp = new TempDir();
        var (stage, em0, em1, _) = Open(tmp);
        Assert.True(em0.SpawnsAtStart);
        Assert.True(em1.SpawnsAtStart);
        Assert.Empty(stage.Warnings);
    }

    [Fact]
    public void MovingAnItemMovesItsItemSetCopy()
    {
        using var tmp = new TempDir();
        var (stage, _, _, item) = Open(tmp);
        item.Position = new Vector3(50, 60, 70);
        item.Angle = new Vector3(0, 1, 0);
        var set = item.Info.Children("mItemSet").Single();
        Assert.Equal(new Vector3(50, 60, 70), set.GetVector3("Pos"));
        Assert.Equal(new Vector3(0, 1, 0), set.GetVector3("Ang"));
    }

    [Theory]
    [InlineData("uWp06", 262L)]
    [InlineData("uWp3e", 318L)]
    [InlineData("uIt0301", 769L)]
    [InlineData("uIt0608", 1544L)]
    [InlineData("uEm10", null)]
    public void ItemIdRuleMatchesGameData(string unit, long? id) => Assert.Equal(id, StageDocument.ItemIdFor(unit));

    [Fact]
    public void ReplacingAnItemUpdatesItemIdAndUndoRestores()
    {
        using var tmp = new TempDir();
        var (stage, _, _, item) = Open(tmp);
        Assert.Equal(["uIt0301", "uWp06"], stage.ReplacementCandidates(item));
        var stack = new CommandStack();
        stack.Execute(new SetUnitClassCommand(stage, [item], "uIt0301"));
        Assert.Equal("uIt0301", item.UnitClass);
        Assert.Equal(769, item.ItemId);
        Assert.True(item.IsModified);
        stack.Undo();
        Assert.Equal("uWp06", item.UnitClass);
        Assert.Equal(262, item.ItemId);
        Assert.False(item.Resource.IsDirty);
    }

    [Fact]
    public void EnemyTypeChangeCopiesTypeDataButKeepsPlacementAndUndoes()
    {
        using var tmp = new TempDir();
        var (stage, em0, em1, _) = Open(tmp);   // em0 uEm10 life 800, em1 uEm62 life 1
        // Make em1 share em0's record layout for this fixture: both use cSetInfoEm10.
        var pos = em0.Position;
        var stack = new CommandStack();
        stack.Execute(new SetUnitClassCommand(stage, [em0], "uEm62"));
        Assert.Equal("uEm62", em0.UnitClass);
        Assert.Equal(1, em0.Info.GetInteger("mLife"));          // type data from the uEm62 record
        Assert.Equal(pos, em0.Position);                         // placement kept
        stack.Undo();
        Assert.Equal("uEm10", em0.UnitClass);
        Assert.Equal(800, em0.Info.GetInteger("mLife"));
        Assert.False(em0.Resource.IsDirty);
    }

    [Fact]
    public void HealthEditIsUndoableSavedAndBuilt()
    {
        using var tmp = new TempDir();
        var (stage, em0, em1, _) = Open(tmp);
        var stack = new CommandStack();
        stack.Execute(new SetFieldCommand([em0, em1], "mLife", "2500"));
        Assert.Equal(2500, em0.Info.GetInteger("mLife"));
        Assert.True(em0.IsModified);
        Assert.Contains("mLife", em0.ChangedFields);
        stack.Undo();
        Assert.Equal(800, em0.Info.GetInteger("mLife"));
        Assert.False(em0.IsModified);
        stack.Redo();

        var proj = new EditorProject { StageId = "s999", SourceArchiveSha256 = stage.ArchiveSha256 };
        proj.CaptureFrom(stage);
        string path = Path.Combine(tmp.Path, "p.re5proj");
        proj.Save(path);
        var fresh = StageDocument.Open(stage.ArchivePath, "s999");
        Assert.Empty(EditorProject.Load(path).ApplyTo(fresh));
        Assert.Equal(2500, fresh.Entities[1].Info.GetInteger("mLife"));

        var result = RE5Editor.Core.Build.ModBuilder.Build(stage, Path.Combine(tmp.Path, "out"), _ => false);
        Assert.True(result.Success, result.Report);
        Assert.Equal(2500, StageDocument.Open(result.OutputArchive, "s999").Entities[0].Info.GetInteger("mLife"));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-1")]          // mLife is unsigned
    [InlineData("99999999999")]
    public void InvalidFieldValuesAreRefused(string v)
    {
        using var tmp = new TempDir();
        var (_, em0, _, _) = Open(tmp);
        Assert.Throws<ArgumentException>(() => new SetFieldCommand([em0], "mLife", v));
    }

    [Fact]
    public void ReplacementOutsideCandidatesIsRefused()
    {
        using var tmp = new TempDir();
        var (stage, em0, _, _) = Open(tmp);
        Assert.Throws<ArgumentException>(() => new SetUnitClassCommand(stage, [em0], "uEm99"));
    }

    [Fact]
    public void DuplicateAppendsRecordAndSpawnReferenceAndUndoIsExact()
    {
        using var tmp = new TempDir();
        var (stage, em0, _, _) = Open(tmp);
        var fsm = stage.Fsms.Single();
        var stack = new CommandStack();
        var cmd = new DuplicateEntitiesCommand(stage, [em0], new Vector3(100, 0, 0));
        stack.Execute(cmd);
        var copy = cmd.Created.Single();
        Assert.Equal(@"stage\s999\soft\merce\s999_em00#2", copy.Id);
        Assert.True(copy.SpawnsAtStart);
        Assert.Equal(em0.Position + new Vector3(100, 0, 0), copy.Position);
        Assert.Equal(5, stage.Entities.Count);
        Assert.True(fsm.IsDirty);

        stack.Undo();
        Assert.Equal(4, stage.Entities.Count);
        Assert.False(fsm.IsDirty);
        Assert.False(em0.Resource.IsDirty);

        stack.Redo();
        Assert.Same(copy, stage.Entities.Last());
        Assert.True(copy.SpawnsAtStart);
    }

    [Fact]
    public void DisableSpawnsRemovesReferencesAndUndoRestoresOrder()
    {
        using var tmp = new TempDir();
        var (stage, em0, em1, _) = Open(tmp);
        var fsm = stage.Fsms.Single();
        var stack = new CommandStack();
        stack.Execute(new DisableSpawnsCommand(stage, [em0, em1]));
        Assert.False(em0.SpawnsAtStart);
        Assert.True(em0.IsSpawnDisabled);
        Assert.Contains(Validator.Run(stage, null), d => d.Code == "U002");
        stack.Undo();
        Assert.False(fsm.IsDirty);
        Assert.True(em0.SpawnsAtStart && em1.SpawnsAtStart);
    }

    [Fact]
    public void StructuralEditsBuildAndVerify()
    {
        using var tmp = new TempDir();
        var (stage, em0, em1, item) = Open(tmp);
        new DuplicateEntitiesCommand(stage, [em0], new Vector3(0, 0, 50)).Do();
        new DisableSpawnsCommand(stage, [em1]).Do();
        new SetUnitClassCommand(stage, [item], "uIt0301").Do();
        item.Position = new Vector3(1, 2, 3);
        var result = RE5Editor.Core.Build.ModBuilder.Build(stage, Path.Combine(tmp.Path, "out"), _ => false);
        Assert.True(result.Success, result.Report);
        var re = StageDocument.Open(result.OutputArchive, "s999");
        Assert.Equal(5, re.Entities.Count);
        Assert.True(re.Entities.Single(e => e.Id.EndsWith("em00#2")).SpawnsAtStart);
        Assert.False(re.Entities.Single(e => e.Id.EndsWith("em00#1")).SpawnsAtStart);
        var ri = re.Entities.Single(e => e.Id == item.Id);
        Assert.Equal(769, ri.ItemId);
        Assert.Equal(new Vector3(1, 2, 3), ri.Info.Children("mItemSet").Single().GetVector3("Pos"));
    }

    [Fact]
    public void ProjectRoundTripsStructuralEdits()
    {
        using var tmp = new TempDir();
        var (stage, em0, em1, item) = Open(tmp);
        new DuplicateEntitiesCommand(stage, [em0], new Vector3(0, 0, 50)).Do();
        new DisableSpawnsCommand(stage, [em1]).Do();
        new SetUnitClassCommand(stage, [item], "uIt0301").Do();
        var proj = new EditorProject { StageId = "s999", SourceArchiveSha256 = stage.ArchiveSha256 };
        proj.CaptureFrom(stage);
        string path = Path.Combine(tmp.Path, "p.re5proj");
        proj.Save(path);

        var fresh = StageDocument.Open(stage.ArchivePath, "s999");
        Assert.Empty(EditorProject.Load(path).ApplyTo(fresh));
        Assert.Equal(stage.BuildArchive(out _), fresh.BuildArchive(out _));
    }
}

internal sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "re5test_" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public void Dispose() { try { Directory.Delete(Path, true); } catch (IOException) { } }
}

public class ItemDuplicateTests
{
    [Fact]
    public void DuplicateItemBuildsReopensAndRoundTripsThroughProject()
    {
        using var tmp = new TempDir();
        var stage = StageTests.SyntheticStage(tmp.Path);
        var item = stage.Entities.First(e => e.Kind == EntityKind.Item);
        Assert.True(StageDocument.CanDuplicate(item));
        int before = stage.Entities.Count;

        var stack = new CommandStack();
        var cmd = new DuplicateEntitiesCommand(stage, [item], new Vector3(0, 0, 150));
        stack.Execute(cmd);
        var copy = cmd.Created.Single();
        Assert.Equal(item.Position + new Vector3(0, 0, 150), copy.Position);
        Assert.Equal(item.ItemId, copy.ItemId);
        Assert.Equal(copy.Position, copy.Info.Children("mItemSet").Single().GetVector3("Pos"));
        Assert.Contains(Validator.Run(stage, null), d => d.Code == "I002" && d.EntityId == copy.Id);
        Assert.DoesNotContain(Validator.Run(stage, null), d => d.Code == "W002");

        stack.Undo();
        Assert.Equal(before, stage.Entities.Count);
        Assert.False(item.Resource.IsDirty);
        stack.Redo();

        var proj = new EditorProject { StageId = "s999", SourceArchiveSha256 = stage.ArchiveSha256 };
        proj.CaptureFrom(stage);
        Assert.All(proj.Overrides, o => Assert.False(o.SpawnsDisabled));
        var fresh = StageDocument.Open(stage.ArchivePath, "s999");
        Assert.Empty(proj.ApplyTo(fresh));
        Assert.Equal(stage.BuildArchive(out _), fresh.BuildArchive(out _));

        var result = RE5Editor.Core.Build.ModBuilder.Build(stage, Path.Combine(tmp.Path, "out"), _ => false);
        Assert.True(result.Success, result.Report);
        var re = StageDocument.Open(result.OutputArchive, "s999");
        var rc = re.Entities.Single(e => e.Id == copy.Id);
        Assert.Equal(copy.Position, rc.Position);
        Assert.Equal(item.UnitClass, rc.UnitClass);
    }

    [Fact]
    public void TimeBonusLifeIsDescribedAsSeconds()
    {
        Assert.Equal("Time bonus (seconds)", FieldCatalog.Describe("mLife", "uOm0100")!.Label);
        Assert.Equal("Health", FieldCatalog.Describe("mLife", "uEm10")!.Label);
        Assert.Null(FieldCatalog.Describe("mLife", "uOm0886"));
    }
}

public class FormationTests
{
    [Theory]
    [InlineData(FormationKind.Line, 5)]
    [InlineData(FormationKind.Circle, 7)]
    [InlineData(FormationKind.Grid, 10)]
    public void ArrangementIsCentredAndSpaced(FormationKind kind, int n)
    {
        var c = new Vector3(100, 50, -300);
        var p = Formation.Arrange(kind, n, c, 150, new Vector3(1, 0, 0));
        Assert.Equal(n, p.Count);
        Assert.All(p, x => Assert.Equal(50, x.Y));
        float minGap = p.SelectMany((a, i) => p.Skip(i + 1).Select(b => Vector3.Distance(a, b))).Min();
        Assert.True(minGap >= 149.9f, $"min gap {minGap}");
        if (kind != FormationKind.Grid) Assert.True(Vector3.Distance(c, p.Aggregate(Vector3.Zero, (s, v) => s + v) / n) < 0.01f);
    }

    [Fact]
    public void RejectsBadSpacing() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Formation.Arrange(FormationKind.Line, 3, Vector3.Zero, float.NaN, Vector3.UnitX));
}

public class NavValidationTests
{
    [Fact]
    public void WarnsWhenMovedEnemyLeavesTheNavMesh()
    {
        using var tmp = new TempDir();
        var stage = StageTests.SyntheticStage(tmp.Path);
        var enemies = stage.Entities.Where(e => e.Kind == EntityKind.Enemy).ToList();
        float y = enemies[0].Position.Y;
        const float s = 100000;
        var verts = new List<Vector3>(); var idx = new List<int>();
        foreach (var h in enemies.Select(e => e.Position.Y).Distinct())
        {
            int b = verts.Count;
            verts.AddRange([new(-s, h, -s), new(s, h, -s), new(s, h, s), new(-s, h, s)]);
            idx.AddRange([b, b + 1, b + 2, b, b + 2, b + 3]);
        }
        var nav = new NavMeshQuery(new OverlayMesh
        {
            EntryPath = "n", Kind = OverlayKind.Navigation, FaceAttributes = new uint[idx.Count / 3],
            Vertices = verts.ToArray(), Indices = idx.ToArray(),
        });
        Assert.DoesNotContain(Validator.Run(stage, null, nav), d => d.Code == "W005");
        enemies[0].Position = enemies[0].Position with { Y = y + 1000 };
        Assert.Contains(Validator.Run(stage, null, nav), d => d.Code == "W005" && d.EntityId == enemies[0].Id);
    }
}

public class SummaryTests
{
    [Fact]
    public void SummaryCountsStartEnemies()
    {
        using var tmp = new TempDir();
        var stage = StageTests.SyntheticStage(tmp.Path);
        string text = RE5Editor.Core.Analysis.EncounterSummary.Build(stage, "merce");
        int start = stage.Entities.Count(e => e.Variant == "merce" && e.SpawnsAtStart);
        Assert.Contains($"At the start: {start} enemies", text);
        Assert.Contains("estimates", text);
    }
}

public class HexDumpTests
{
    [Fact]
    public void RowsInterpretAndFind()
    {
        byte[] d = [.. "LMT\0"u8.ToArray(), 0x33, 0x00, 0x02, 0x00, .. BitConverter.GetBytes(1.5f), 0xFF];
        var (off, hex, asc) = RE5Editor.Core.Analysis.HexDump.Row(d, 0);
        Assert.Equal("00000000", off);
        Assert.StartsWith("4C 4D 54 00 33 00 02 00  00 00 C0 3F FF", hex);
        Assert.Equal("LMT.3......?", asc[..12]);
        var v = RE5Editor.Core.Analysis.HexDump.Interpret(d, 4).ToDictionary(x => x.Type, x => x.Value);
        Assert.Equal("51 / 51", v["u16 / s16"]);
        Assert.Equal("1.5", RE5Editor.Core.Analysis.HexDump.Interpret(d, 8).Single(x => x.Type == "f32").Value);
        Assert.Equal("LMT", RE5Editor.Core.Analysis.HexDump.Interpret(d, 0).Single(x => x.Type == "ASCII").Value);
        Assert.Equal(8, RE5Editor.Core.Analysis.HexDump.Find(d, RE5Editor.Core.Analysis.HexDump.ParsePattern("00 00 C0 3F")!, 1));
        Assert.Equal(0, RE5Editor.Core.Analysis.HexDump.Find(d, RE5Editor.Core.Analysis.HexDump.ParsePattern("\"LMT\"")!, 5)); // wraps
        Assert.Null(RE5Editor.Core.Analysis.HexDump.ParsePattern("XYZ"));
    }
}
