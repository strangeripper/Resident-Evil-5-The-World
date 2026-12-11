using RE5Editor.Core.Arc;
using RE5Editor.Core.Build;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Project;
using RE5Editor.Core.Stage;
using RE5Editor.Core.Validation;
using Xunit;

namespace RE5Editor.Tests;

public class SpawnGroupTests
{
    internal static StageDocument Open(TempDir tmp)
    {
        var arcBytes = ArcWriter.Build(
        [
            new ArcWriteEntry { Path = @"stage\s999\soft\merce\s999_em01", TypeHash = ResourceTypes.Layout,
                Data = Fixtures.LayoutXfs(("uEm10", 0, 0, 0, 0, 800), ("uEm10", 10, 0, 0, 0, 800), ("uEm11", 20, 0, 0, 0, 800)) },
            new ArcWriteEntry { Path = @"stage\s999\soft\merce\fsm\EmSetArea0", TypeHash = ResourceTypes.AiFsm,
                Data = Fixtures.EnemyAddFsmXfs("EmAdd1_p0000", 0.5f, 12, 2, 3, (1, 0), (1, 1), (1, 2)) },
            new ArcWriteEntry { Path = @"stage\s999\soft\merce\fsm\fix\BossEmSet", TypeHash = ResourceTypes.AiFsm,
                Data = Fixtures.BossFsmXfs(20, 1, 2) },
            new ArcWriteEntry { Path = @"stage\s999\soft\merce\fsm\fix\StartEmSet", TypeHash = ResourceTypes.AiFsm,
                Data = Fixtures.StartFsmXfs(1, 0) },
            new ArcWriteEntry { Path = @"stage\s999\soft\merce\s999_fsm", TypeHash = TriggerAreas.AreaTableType,
                Data = Fixtures.AreaTableXfs((6, "EmSetArea0", -100, -100, 100, 100, -50, 500), (7, "", 500, 500, 600, 600, 0, 100)) },
        ]);
        string path = Path.Combine(tmp.Path, "s999.arc");
        File.WriteAllBytes(path, arcBytes);
        return StageDocument.Open(path, "s999");
    }

    [Fact]
    public void GroupsAreFoundWithStableIdAndStock()
    {
        using var tmp = new TempDir();
        var stage = Open(tmp);
        var g = Assert.Single(stage.SpawnGroups);
        Assert.Equal(@"stage\s999\soft\merce\fsm\EmSetArea0#EmAdd1_p0000", g.Id);
        Assert.Equal("merce", g.Variant);
        Assert.Equal("EmSetArea0", g.FsmName);
        Assert.Equal("12", g.Get("mKeepEmNum"));
        Assert.Equal("0.5", g.Get("mWaitTimer"));
        Assert.Equal(3, g.Stock.Count);
        Assert.Equal(3, stage.StockEntities(g).Count());
        Assert.False(g.IsModified);
    }

    [Fact]
    public void EditUndoRedoAndValidation()
    {
        using var tmp = new TempDir();
        var stage = Open(tmp);
        var g = stage.SpawnGroups[0];
        var stack = new CommandStack();
        stack.Execute(new SetGroupFieldCommand([g], "mKeepEmNum", "30"));
        Assert.Equal("30", g.Get("mKeepEmNum"));
        Assert.Equal(["mKeepEmNum"], g.ChangedFields);
        var diags = Validator.Run(stage, null);
        Assert.Contains(diags, d => d.Code == "U005");
        Assert.Contains(diags, d => d.Code == "I003"); // 30 > 3 in stock
        stack.Undo();
        Assert.Equal("12", g.Get("mKeepEmNum"));
        Assert.False(g.IsModified);
        stack.Redo();
        Assert.Equal("30", g.Get("mKeepEmNum"));

        stack.Execute(new SetGroupFieldCommand([g], "mMinEmNum", "40"));
        Assert.Contains(Validator.Run(stage, null), d => d.Code == "W004");
    }

    [Theory]
    [InlineData("mKeepEmNum", "-1")]
    [InlineData("mKeepEmNum", "101")]
    [InlineData("mKeepEmNum", "abc")]
    [InlineData("mWaitTimer", "-2")]
    [InlineData("mWaitTimer", "NaN")]
    [InlineData("mStockList", "1")]
    public void InvalidValuesAreRefused(string field, string value)
    {
        using var tmp = new TempDir();
        var stage = Open(tmp);
        Assert.Throws<ArgumentException>(() => new SetGroupFieldCommand([stage.SpawnGroups[0]], field, value));
        Assert.False(stage.SpawnGroups[0].IsModified);
    }

    [Fact]
    public void ProjectAndBuildCarryGroupSettings()
    {
        using var tmp = new TempDir();
        var stage = Open(tmp);
        var g = stage.SpawnGroups[0];
        new SetGroupFieldCommand([g], "mKeepEmNum", "20").Do();
        new SetGroupFieldCommand([g], "mWaitTimer", "2.5").Do();

        var proj = new EditorProject { StageId = "s999", SourceArchiveSha256 = stage.ArchiveSha256 };
        proj.CaptureFrom(stage);
        string path = Path.Combine(tmp.Path, "p.re5proj");
        proj.Save(path);
        var fresh = StageDocument.Open(stage.ArchivePath, "s999");
        Assert.Empty(EditorProject.Load(path).ApplyTo(fresh));
        Assert.Equal(stage.BuildArchive(out _), fresh.BuildArchive(out _));

        var result = ModBuilder.Build(stage, Path.Combine(tmp.Path, "out"), _ => false);
        Assert.True(result.Success, result.Report);
        Assert.Contains("Edited spawn groups verified after reopening: 1", result.Report);
        var rebuilt = StageDocument.Open(result.OutputArchive, "s999").SpawnGroups[0];
        Assert.Equal("20", rebuilt.Get("mKeepEmNum"));
        Assert.Equal("2.5", rebuilt.Get("mWaitTimer"));
        Assert.Equal(3, rebuilt.Stock.Count);
    }
}

public class PresetTests
{
    [Fact]
    public void PresetAppliesAsOneUndoStepAndRoundTripsJson()
    {
        using var tmp = new TempDir();
        var stage = SpawnGroupTests.Open(tmp);
        var g = stage.SpawnGroups[0];
        var stack = new CommandStack();
        var relaxed = EncounterPreset.BuiltIn.Single(p => p.Name == "Relaxed");
        stack.Execute(relaxed.CreateCommand(stage.SpawnGroups));
        Assert.Equal("6", g.Get("mKeepEmNum"));
        Assert.Equal("1", g.Get("mAddEmNum"));
        Assert.Equal("4", g.Get("mWaitTimer"));
        stack.Undo();
        Assert.Equal("12", g.Get("mKeepEmNum"));
        Assert.Equal("0.5", g.Get("mWaitTimer"));
        Assert.False(g.IsModified);

        var back = EncounterPreset.FromJson(EncounterPreset.Capture("mine", g).ToJson());
        Assert.Equal("12", back.GroupFields["mKeepEmNum"]);
        foreach (var p in EncounterPreset.BuiltIn) { stack.Execute(p.CreateCommand(stage.SpawnGroups)); stack.Undo(); }
        var bad = new EncounterPreset { Name = "bad", GroupFields = new() { ["mUnknown"] = "1" } };
        Assert.Throws<ArgumentException>(() => bad.CreateCommand(stage.SpawnGroups));
    }
}

public class TriggerAreaTests
{
    [Fact]
    public void AreasLoadEditUndoAndCarryThroughProjectAndBuild()
    {
        using var tmp = new TempDir();
        var stage = SpawnGroupTests.Open(tmp);
        Assert.Equal(2, stage.TriggerAreas.Count);
        var g = stage.SpawnGroups[0];
        var a = Assert.Single(stage.AreasFor(g));
        Assert.Equal(@"stage\s999\soft\merce\s999_fsm#0", a.Id);
        Assert.True(a.IsEditable);
        Assert.Equal(new System.Numerics.Vector2(200, 200), a.Size);
        Assert.True(a.Contains(new(0, 0, 0)));
        Assert.False(a.Contains(new(150, 0, 0)));
        Assert.Empty(stage.DirtyResources);

        var stack = new CommandStack();
        stack.Execute(new SetAreaBoxCommand(a, new(1000, 0), new(400, 300), 10, 800));
        Assert.Equal(new System.Numerics.Vector2(1000, 0), a.Center);
        Assert.Equal(new System.Numerics.Vector2(400, 300), a.Size);
        Assert.Equal(10, a.FloorY); Assert.Equal(800, a.Height);
        Assert.All(a.Corners, c => Assert.Equal(10, c.Y));
        Assert.True(a.Contains(new(1150, 100, 100)));
        Assert.True(a.IsModified);
        Assert.Contains(RE5Editor.Core.Validation.Validator.Run(stage, null), d => d.Code == "U007");
        stack.Undo();
        Assert.False(a.IsModified);
        Assert.Empty(stage.DirtyResources);
        stack.Redo();
        Assert.Throws<ArgumentException>(() => new SetAreaBoxCommand(a, new(0, 0), new(10, 10), 0, 100));

        var proj = new EditorProject { StageId = "s999", SourceArchiveSha256 = stage.ArchiveSha256 };
        proj.CaptureFrom(stage);
        string path = Path.Combine(tmp.Path, "p.axis");
        proj.Save(path);
        var fresh = StageDocument.Open(stage.ArchivePath, "s999");
        Assert.Empty(EditorProject.Load(path).ApplyTo(fresh));
        Assert.Equal(stage.BuildArchive(out _), fresh.BuildArchive(out _));

        var result = ModBuilder.Build(stage, Path.Combine(tmp.Path, "out"), _ => false);
        Assert.True(result.Success, result.Report);
        Assert.Contains("Edited trigger areas verified after reopening: 1", result.Report);
        var rebuilt = StageDocument.Open(result.OutputArchive, "s999").TriggerAreas[0];
        Assert.Equal(new System.Numerics.Vector2(1000, 0), rebuilt.Center);
        Assert.Equal(800, rebuilt.Height);
    }
}

public class KillTriggerTests
{
    [Fact]
    public void KillThresholdLoadsEditsAndBuilds()
    {
        using var tmp = new TempDir();
        var stage = SpawnGroupTests.Open(tmp);
        var k = Assert.Single(stage.KillTriggers);
        Assert.Equal("BossEmSet", k.FsmName);
        Assert.Equal(("init", "Boss1", 20), (k.FromState, k.ToState, k.Kills));
        Assert.Equal("uEm11", Assert.Single(stage.SpawnedBy(k)).UnitClass);

        var stack = new CommandStack();
        stack.Execute(new SetKillThresholdCommand(k, 3));
        Assert.Equal(3, k.Kills);
        Assert.Contains(RE5Editor.Core.Validation.Validator.Run(stage, null), d => d.Code == "U008");
        stack.Undo();
        Assert.False(k.IsModified);
        Assert.Empty(stage.DirtyResources);
        stack.Redo();
        Assert.Throws<ArgumentException>(() => new SetKillThresholdCommand(k, -1));

        var proj = new EditorProject { StageId = "s999", SourceArchiveSha256 = stage.ArchiveSha256 };
        proj.CaptureFrom(stage);
        string path = Path.Combine(tmp.Path, "k.axis");
        proj.Save(path);
        var fresh = StageDocument.Open(stage.ArchivePath, "s999");
        Assert.Empty(EditorProject.Load(path).ApplyTo(fresh));
        Assert.Equal(3, fresh.KillTriggers[0].Kills);

        var result = ModBuilder.Build(stage, Path.Combine(tmp.Path, "out"), _ => false);
        Assert.True(result.Success, result.Report);
        Assert.Contains("Edited kill triggers verified after reopening: 1", result.Report);
        Assert.Equal(3, StageDocument.Open(result.OutputArchive, "s999").KillTriggers[0].Kills);
    }
}

public class FsmGraphTests
{
    [Fact]
    public void GraphShowsStatesTransitionsAndEditableKillCondition()
    {
        using var tmp = new TempDir();
        var stage = SpawnGroupTests.Open(tmp);
        var boss = stage.Fsms.Single(f => f.Entry.Path.EndsWith("BossEmSet"));
        var g = FsmGraph.Build(boss, stage.KillTriggers);
        Assert.Equal("BossEmSet", g.Name);
        Assert.Equal(["init", "Boss1"], g.States.Select(s => s.Name));
        Assert.True(g.States[0].IsInitial);
        var t = Assert.Single(g.Transitions);
        Assert.Equal("kills ≥ 20", t.Condition);
        Assert.Same(stage.KillTriggers[0], t.Kill);
        Assert.Equal("EnemySet", g.States[1].Actions[0].Name);
        Assert.NotEqual(g.States[0].Y, g.States[1].Y); // auto layout puts Boss1 below init
    }
}
