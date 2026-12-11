using RE5Editor.Core.Analysis;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Project;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

/// <summary>"Enemies from another map" against the local install (passes trivially without the game). Game files are only read.</summary>
public class EnemyLineupTests
{
    private static string? Archive()
    {
        string root = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        string dir = Path.Combine(root, "nativePC_MT", "Image", "Archive");
        return File.Exists(Path.Combine(dir, "s407.arc")) && File.Exists(Path.Combine(dir, "s402.arc")) ? dir : null;
    }

    private static string Sig(StageDocument d) =>
        string.Join("|", d.Entities.Where(e => e.Variant == "merce" && e.Kind == EntityKind.Enemy).Select(e => $"{e.Id}:{e.UnitClass}:{e.Position}"))
        + "#" + string.Join(",", d.SpawnReferences.Select(r => $"{r.Type}/{r.No0}/{r.No1}"));

    [Fact]
    public void PrisonWithVillageEnemies_BossesSwapAcrossRecordKinds_UndoAndProjectRoundTrip()
    {
        if (Archive() is not { } dir) return;
        var lib = new EnemyTemplateLibrary(dir);
        var doc = StageDocument.Open(Path.Combine(dir, "s407.arc"), "s407");
        doc.ExternalTemplate = lib.Find;
        string before = Sig(doc);
        var source = EnemyLineup.Of(StageDocument.Open(Path.Combine(dir, "s402.arc"), "s402"), "merce");
        Assert.Contains(source, s => s.Boss && s.Unit == "uEm24");

        var r = EnemyLineup.Apply(doc, "merce", source, "s402");
        Assert.NotNull(r.Command);
        r.Command!.Do();
        var bosses = EnemyLineup.Bosses(doc, "merce");
        Assert.NotEmpty(bosses);
        Assert.All(bosses, b => Assert.Equal("uEm24", b.UnitClass)); // Prison bosses are cSetInfoEnemy records; giants need cSetInfoEm10 copies.
        Assert.True(doc.Entities.Count(e => e.Variant == "merce" && e.UnitClass == "uEm12") > 100); // town majini → village majini
        string after = Sig(doc);

        var proj = new EditorProject { StageId = "s407", SourceArchiveSha256 = doc.ArchiveSha256 };
        proj.CaptureFrom(doc);
        string pj = Path.Combine(Path.GetTempPath(), $"re5axis_lineuptest_{Environment.ProcessId}.axis");
        proj.Save(pj);
        var doc2 = StageDocument.Open(Path.Combine(dir, "s407.arc"), "s407");
        doc2.ExternalTemplate = lib.Find;
        var problems = EditorProject.Load(pj).ApplyTo(doc2);
        File.Delete(pj);
        Assert.Empty(problems.Where(p => !p.StartsWith("Source archive fingerprint")));
        Assert.Equal(after, Sig(doc2));

        r.Command.Undo();
        Assert.Equal(before, Sig(doc));
        r.Command.Do();
        Assert.Equal(after, Sig(doc));
    }
}

/// <summary>New kind of record in a layout file (Chainsaw Majini on the Prison), against the local install.</summary>
public class NewKindTests
{
    [Fact]
    public void ChainsawOnPrison_AddsClass_ReopensAndUndoRestoresBytes()
    {
        string root = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        string dir = Path.Combine(root, "nativePC_MT", "Image", "Archive");
        if (!File.Exists(Path.Combine(dir, "s407.arc")) || !File.Exists(Path.Combine(dir, "s406.arc"))) return;
        var doc = StageDocument.Open(Path.Combine(dir, "s407.arc"), "s407");
        doc.ExternalTemplate = new EnemyTemplateLibrary(dir).Find;
        Assert.DoesNotContain(doc.Entities, e => e.InfoClass == "cSetInfoEm22");
        var start = doc.Entities.First(e => e.Variant == "merce" && e.SpawnsAtStart && e.Kind == EntityKind.Enemy);
        var file = start.Resource.Document;
        byte[] original = file.Serialize();
        int classes = file.Classes.Count;

        var cmd = AddEnemyCommand.Create(doc, "merce", "uEm22", AddEnemyCommand.RandomSkin, start.Position + new System.Numerics.Vector3(100, 0, 0));
        Assert.True(cmd.NewKind);
        cmd.Do();
        var e = cmd.Created!;
        Assert.Equal("cSetInfoEm22", e.InfoClass);
        Assert.True(e.SpawnsAtStart);
        var re = RE5Editor.Core.Xfs.XfsDocument.Parse(e.Resource.Document.Serialize());
        Assert.Equal(classes + 1, re.Classes.Count);
        var rec = re.Root.Require("mSetInfos").Values.OfType<RE5Editor.Core.Xfs.XfsObject>().Last();
        Assert.Equal("uEm22", rec.GetString("mUnitClass"));
        Assert.Equal(e.Position, rec.Children("mpInfo").First().GetVector3("mPosition"));

        cmd.Undo();
        Assert.Equal(original, file.Serialize());
        cmd.Do();
        Assert.Equal("uEm22", cmd.Created!.UnitClass);
    }
}
