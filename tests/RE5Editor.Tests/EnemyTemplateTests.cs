using RE5Editor.Core.Analysis;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

/// <summary>Type change with type data from another stage (Enemy Catalogue, types not on the map).</summary>
public class EnemyTemplateTests
{
    [Fact]
    public void SetUnitClassTakesTypeDataFromAnotherStage()
    {
        using var tmp = new TempDir();
        var stage = SpawnGroupTests.Open(tmp);
        using var tmp2 = new TempDir();
        var other = SpawnGroupTests.Open(tmp2);
        var t = other.Entities.First(x => x.Kind == EntityKind.Enemy && x.InfoClass == "cSetInfoEm10");
        t.Record.SetString("mUnitClass", "uEm14");
        t.Info.SetInteger("mLife", 1234);

        var e = stage.Entities.First(x => x.Kind == EntityKind.Enemy && x.InfoClass == "cSetInfoEm10");
        var pos = e.Position;
        Assert.False(stage.CanSetUnitClass(e, "uEm14")); // no template source yet
        stage.ExternalTemplate = (u, i) => u == "uEm14" && i == "cSetInfoEm10" ? t.Info : null;
        Assert.True(stage.CanSetUnitClass(e, "uEm14"));
        Assert.Contains("cSetInfoEm10", EnemyTemplateLibrary.InfoClassesOf("uEm14"));

        stage.SetUnitClass(e, "uEm14");
        Assert.Equal("uEm14", e.UnitClass);
        Assert.Equal(1234, e.Info.GetInteger("mLife"));
        Assert.Equal(pos, e.Position); // placement is kept
        Assert.Throws<InvalidOperationException>(() => stage.SetUnitClass(e, "uEm99Nothing"));
    }

    [Fact]
    public void GenericClassIsTriedLast()
    {
        var infos = EnemyTemplateLibrary.InfoClassesOf("uEm0b");
        Assert.Equal(["cSetInfoEm0b", "cSetInfoEnemy"], infos);
    }
}
