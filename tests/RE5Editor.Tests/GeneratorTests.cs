using RE5Editor.Core.Editing;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

public class GeneratorTests
{
    private static string Snapshot(StageDocument s) =>
        string.Join(";", s.Entities.Select(e => $"{e.Id}={e.UnitClass}@{e.Position}")) + "|" + string.Join(",", s.KillTriggers.Select(k => k.Kills));

    [Fact]
    public void SameSeedSameResultAndUndoRestores()
    {
        using var tmp = new TempDir();
        var a = SpawnGroupTests.Open(tmp);
        string before = Snapshot(a);
        var gen = new EncounterGenerator { Seed = 7, Variant = "merce", SwapChance = 1, BossTimingSpread = 0.5 };
        var ra = gen.Create(a, null);
        Assert.NotNull(ra.Command);
        var stack = new CommandStack();
        stack.Execute(ra.Command!);
        string after = Snapshot(a);
        Assert.NotEqual(before, after);

        using var tmp2 = new TempDir();
        var b = SpawnGroupTests.Open(tmp2);
        gen.Create(b, null).Command?.Do();
        Assert.Equal(after.Replace(tmp.Path, ""), Snapshot(b).Replace(tmp2.Path, ""));

        // Bosses keep their type by default.
        var boss = a.SpawnedBy(a.KillTriggers[0]).Single();
        Assert.Equal(boss.OriginalUnitClass, boss.UnitClass);
        Assert.True(a.KillTriggers[0].Kills >= 1);

        stack.Undo();
        Assert.Equal(before, Snapshot(a));
        Assert.Empty(a.DirtyResources);
    }

    [Fact]
    public void NoOptionsMeansNoCommand()
    {
        using var tmp = new TempDir();
        var s = SpawnGroupTests.Open(tmp);
        var r = new EncounterGenerator { Seed = 1, SwapChance = 0 }.Create(s, null);
        Assert.Null(r.Command);
    }
}

public class GeneratorRandomizerTests
{
    [Fact]
    public void ExtraEnemiesBossesAtStartAndMaxAtOnce()
    {
        using var tmp = new TempDir();
        var s = SpawnGroupTests.Open(tmp);
        int before = s.Entities.Count(e => e.Kind == EntityKind.Enemy);
        var bossClass = s.SpawnedBy(s.KillTriggers[0]).Single().OriginalUnitClass;
        var gen = new EncounterGenerator { Seed = 3, SwapChance = 0, ExtraEnemies = 1, BossesAtStart = 1, MaxAtOnceFactor = 2 };
        var r = gen.Create(s, null);
        var stack = new CommandStack();
        stack.Execute(r.Command!);
        Assert.True(s.Entities.Count(e => e.Kind == EntityKind.Enemy) > before);
        var startBoss = Assert.Single(s.Entities, e => e.IsAdded && e.SpawnsAtStart && e.UnitClass == bossClass);
        Assert.All(startBoss.References, r => Assert.Contains("StartEmSet", r));
        Assert.Contains(s.SpawnGroups, g => g.IsModified);
        stack.Undo();
        Assert.Equal(before, s.Entities.Count(e => e.Kind == EntityKind.Enemy));
        Assert.Empty(s.DirtyResources);
        stack.Redo();
        var b = RE5Editor.Core.Build.ModBuilder.Build(s, Path.Combine(tmp.Path, "out"), _ => false);
        Assert.True(b.Success, b.Report);
    }
}
