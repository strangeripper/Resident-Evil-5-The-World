using RE5Editor.Core.Analysis;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

public class TypeCatalogTests
{
    [Fact]
    public void CountsPlacementsStartGroupsAndBosses()
    {
        using var tmp = new TempDir();
        var s = SpawnGroupTests.Open(tmp);
        var cat = TypeCatalog.Build(s, "merce");
        Assert.Equal(s.Entities.Count(e => e.Variant == "merce"), cat.Sum(e => e.Placed));
        var boss = s.SpawnedBy(s.KillTriggers[0]).Single();
        var be = cat.Single(e => e.UnitClass == boss.UnitClass && e.Kind == boss.Kind);
        Assert.True(be.Bosses >= 1);
        Assert.Equal(s.Entities.Count(e => e.Variant == "merce" && e.SpawnsAtStart), cat.Sum(e => e.AtStart));
        Assert.Equal("Majini (town)", cat.FirstOrDefault(e => e.UnitClass == "uEm10")?.Name);
    }
}
