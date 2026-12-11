using System.Numerics;
using RE5Editor.Core.Arc;
using RE5Editor.Core.Build;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Integrity;
using RE5Editor.Core.Project;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

public class PlayerStartTests
{
    private static StageDocument OpenWithCore(TempDir tmp)
    {
        SpawnGroupTests.Open(tmp); // writes s999.arc
        var core = ArcWriter.Build(
        [
            new ArcWriteEntry { Path = @"stage\s998\soft\s998", TypeHash = PlayerStartSet.TypeHash, Data = Fixtures.StartsXfs((1, 2, 3, 0.5f)) },
            new ArcWriteEntry { Path = @"stage\s999\soft\s999", TypeHash = PlayerStartSet.TypeHash, Data = Fixtures.StartsXfs((10, 0, 20, 1f), (30, 5, 40, -1f)) },
        ]);
        File.WriteAllBytes(Path.Combine(tmp.Path, PlayerStartSet.ArchiveName), core);
        return StageDocument.Open(Path.Combine(tmp.Path, "s999.arc"), "s999");
    }

    [Fact]
    public void StartsLoadEditUndoProjectAndBuild()
    {
        using var tmp = new TempDir();
        var s = OpenWithCore(tmp);
        var ps = Assert.IsType<PlayerStartSet>(s.PlayerStarts);
        Assert.Equal(2, ps.Starts.Count);
        Assert.Equal(new Vector3(30, 5, 40), ps.Starts[1].Position);
        Assert.Equal(new Vector3(-100, 0, 250), ps.Starts[1].PartnerOffset);

        var stack = new CommandStack();
        stack.Execute(new SetPlayerStartCommand(ps.Starts[1], new Vector3(100, 6, 200), 2f));
        Assert.True(ps.IsModified);
        stack.Undo();
        Assert.False(ps.IsModified);
        stack.Redo();
        Assert.Throws<ArgumentException>(() => new SetPlayerStartCommand(ps.Starts[0], new Vector3(float.NaN, 0, 0), 0));

        var proj = new EditorProject { StageId = "s999", SourceArchiveSha256 = s.ArchiveSha256 };
        proj.CaptureFrom(s);
        string pp = Path.Combine(tmp.Path, "p.axis");
        proj.Save(pp);
        var fresh = StageDocument.Open(s.ArchivePath, "s999");
        Assert.Empty(EditorProject.Load(pp).ApplyTo(fresh));
        Assert.Equal(new Vector3(100, 6, 200), fresh.PlayerStarts!.Starts[1].Position);

        string outRoot = Path.Combine(tmp.Path, "out");
        var r = ModBuilder.Build(s, outRoot, _ => false);
        Assert.True(r.Success, r.Report);
        Assert.NotNull(r.CoreArchive);
        Assert.Contains("Edited player starts verified after reopening: 1", r.Report);
        var built = StageDocument.Open(r.OutputArchive, "s999");
        Assert.Equal(2f, built.PlayerStarts!.Starts[1].Angle);
        // The other stage's entry is untouched.
        var cmp = ArcIntegrity.Compare(File.ReadAllBytes(ps.ArchivePath), File.ReadAllBytes(r.CoreArchive!));
        Assert.True(cmp.OnlyExpectedChanges(new HashSet<string> { ps.Entry.Key }));

        // A later build without start edits removes the stale CoreResource output.
        stack.Undo();
        var r2 = ModBuilder.Build(s, outRoot, _ => false);
        Assert.True(r2.Success, r2.Report);
        Assert.Null(r2.CoreArchive);
        Assert.False(File.Exists(r.CoreArchive));
    }

    [Fact]
    public void NoCoreResourceMeansNoStarts()
    {
        using var tmp = new TempDir();
        Assert.Null(SpawnGroupTests.Open(tmp).PlayerStarts);
    }
}
