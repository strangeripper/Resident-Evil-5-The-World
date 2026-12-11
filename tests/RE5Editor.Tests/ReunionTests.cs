using System.Numerics;
using RE5Editor.Core.Arc;
using RE5Editor.Core.Build;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Integrity;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

/// <summary>Reunion data: the "mercedc" variant lives in sNNNSub.arc next to the stage archive.</summary>
public class ReunionTests
{
    private static StageDocument OpenWithSub(TempDir tmp)
    {
        SpawnGroupTests.Open(tmp); // writes s999.arc (merce)
        var sub = ArcWriter.Build(
        [
            new ArcWriteEntry { Path = @"sound\bgm_dc\radio", TypeHash = 0x12345678, Data = new byte[] { 1, 2, 3, 4 } },
            new ArcWriteEntry { Path = @"stage\s999\soft\mercedc\s999_em01", TypeHash = ResourceTypes.Layout,
                Data = Fixtures.LayoutXfs(("uEm30", 5, 0, 5, 0, 800), ("uEm10", 15, 0, 5, 0, 800)) },
            new ArcWriteEntry { Path = @"stage\s999\soft\mercedc\fsm\EmSetArea0", TypeHash = ResourceTypes.AiFsm,
                Data = Fixtures.EnemyAddFsmXfs("EmAdd1_p0000", 0.5f, 12, 2, 3, (1, 0), (1, 1)) },
        ]);
        File.WriteAllBytes(Path.Combine(tmp.Path, "s999Sub.arc"), sub);
        return StageDocument.Open(Path.Combine(tmp.Path, "s999.arc"), "s999");
    }

    [Fact]
    public void SubVariantLoadsEditsAndBuildsIntoItsOwnArchive()
    {
        using var tmp = new TempDir();
        var s = OpenWithSub(tmp);
        Assert.Contains("mercedc", s.Variants);
        Assert.Contains("merce", s.Variants);
        var dc = s.Entities.Where(e => e.Variant == "mercedc").ToList();
        Assert.Equal(2, dc.Count);
        Assert.All(dc, e => Assert.Single(e.References)); // linked to the FSM in the Sub archive
        Assert.Single(s.SpawnGroups, g => g.Variant == "mercedc");

        var stack = new CommandStack();
        var before = new EntityTransform(dc[0].Position, dc[0].Angle);
        stack.Execute(new SetTransformCommand("move", [dc[0]], [before], [before with { Position = dc[0].Position + new Vector3(50, 0, 0) }]));
        Assert.True(s.SubIsDirty);

        var r = ModBuilder.Build(s, Path.Combine(tmp.Path, "out"), _ => false);
        Assert.True(r.Success, r.Report);
        Assert.NotNull(r.SubArchive);
        // Main archive unchanged; Sub archive only the edited layout replaced.
        Assert.Equal(ArcIntegrity.Sha256Hex(File.ReadAllBytes(s.ArchivePath)), ArcIntegrity.Sha256Hex(File.ReadAllBytes(r.OutputArchive)));
        var cmp = ArcIntegrity.Compare(File.ReadAllBytes(s.SubArchivePath!), File.ReadAllBytes(r.SubArchive!));
        Assert.True(cmp.OnlyExpectedChanges(new HashSet<string> { dc[0].Resource.Entry.Key }));
        var built = StageDocument.Open(r.OutputArchive, "s999");
        Assert.Equal(dc[0].Position, built.Entities.Single(e => e.Id == dc[0].Id).Position);

        // Undo, rebuild: stale Sub output is removed.
        stack.Undo();
        Assert.False(s.SubIsDirty);
        var r2 = ModBuilder.Build(s, Path.Combine(tmp.Path, "out"), _ => false);
        Assert.True(r2.Success, r2.Report);
        Assert.Null(r2.SubArchive);
        Assert.False(File.Exists(r.SubArchive));
    }

    [Fact]
    public void NoSubArchiveMeansNoReunionVariant()
    {
        using var tmp = new TempDir();
        var s = SpawnGroupTests.Open(tmp);
        Assert.Null(s.SubArchive);
        Assert.DoesNotContain("mercedc", s.Variants);
        Assert.Null(s.BuildSubArchive(out _));
    }
}
