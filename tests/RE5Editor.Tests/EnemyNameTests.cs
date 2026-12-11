using RE5Editor.Core.Analysis;

namespace RE5Editor.Tests;

public class EnemyNameTests
{
    [Theory]
    [InlineData("uEm20", "Executioner")]          // seen in game (M8)
    [InlineData("uEm22", "Chainsaw Majini")]      // reference list + game text + render
    [InlineData("uEm85Excella", "Excella")]       // archive file name
    public void NamesComeFromTheBestSource(string unit, string name) => Assert.Equal(name, EnemyCatalog.NameOf(unit));

    [Fact]
    public void UserNamesWinOverReferenceNamesAndUnsureTypesStayUnnamed()
    {
        Assert.Equal("My boss", EnemyCatalog.NameOf("uEm22", new Dictionary<string, string> { ["uEm22"] = "My boss" }));
        Assert.Null(EnemyCatalog.NameOf("uEm0d"));
    }
}

public class NewKindLabelTests
{
    [Fact]
    public void LabelsFollowInGameTests()
    {
        Assert.Contains("works in game", RE5Editor.Core.Analysis.EnemyCatalog.NewKindLabel("uEm22"));
        Assert.Contains("works in game", RE5Editor.Core.Analysis.EnemyCatalog.NewKindLabel("uEm0c"));
        Assert.Contains("unstable", RE5Editor.Core.Analysis.EnemyCatalog.NewKindLabel("uEm80"));
        Assert.Contains("uEm32", RE5Editor.Core.Analysis.EnemyCatalog.NewKindBlocked); // Licker: black, no hit box (M23a)
    }
}

public class ModMapTests
{
    [Fact]
    public void BorrowedSceneryHelpersAreRecognised()
    {
        Assert.True(RE5Editor.Core.Stage.StageDocument.IsBackdropModel("s102_00_SKY"));      // Allyson mod: town sky dome on s403
        Assert.True(RE5Editor.Core.Stage.StageDocument.IsShadowHelperModel("s102_01_syadowmodel"));
        Assert.False(RE5Editor.Core.Stage.StageDocument.IsBackdropModel("s102_00_A"));
    }
}
