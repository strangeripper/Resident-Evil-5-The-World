using System.Numerics;
using RE5Editor.Core.Analysis;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

public class ItemCatalogTests
{
    [Fact]
    public void AddItemOfAnotherTypeSetsUnitClassAndItemIdAndUndoes()
    {
        using var tmp = new TempDir();
        var stage = StageTests.SyntheticStage(tmp.Path);
        int before = stage.Entities.Count;
        Assert.True(AddItemCommand.CanAdd(stage, "merce", "uWp1b"));
        Assert.False(AddItemCommand.CanAdd(stage, "merce", "uEm10")); // not an item

        var cmd = AddItemCommand.Create(stage, "merce", "uWp1b", new Vector3(1, 2, 3));
        var stack = new CommandStack();
        stack.Execute(cmd);
        var e = cmd.Created!;
        Assert.Equal("uWp1b", e.UnitClass);
        Assert.Equal(0x11B, e.Info.Children("mItemSet").Single().GetInteger("ItemId"));
        Assert.Equal(new Vector3(1, 2, 3), e.Position);
        Assert.Equal(before + 1, stage.Entities.Count);

        stack.Undo();
        Assert.Equal(before, stage.Entities.Count);
        stack.Redo();
        Assert.Equal("uWp1b", stage.Entities.Last().UnitClass);
    }

    [Fact]
    public void NamesComeFromUserThenGameText()
    {
        Assert.Equal("Herb (Green)", ItemCatalog.NameOf("uIt0301"));
        Assert.Equal("S&W M500 (magnum)", ItemCatalog.NameOf("uWp1b"));
        Assert.Equal("Rocket launcher", ItemCatalog.NameOf("uWp0d"));
        Assert.Equal("Combo Bonus", ItemCatalog.NameOf("uIt0608"));
        Assert.Equal("Mine", ItemCatalog.NameOf("uIt0301", new Dictionary<string, string> { ["uIt0301"] = "Mine" }));
        Assert.Null(ItemCatalog.NameOf("uIt0701"));
    }

    [Theory]
    [InlineData("uWp1b", ItemCatalog.Category.Weapons)]
    [InlineData("uWp06", ItemCatalog.Category.Grenades)]
    [InlineData("uWp07", ItemCatalog.Category.Grenades)]
    [InlineData("uWp3e", ItemCatalog.Category.Healing)]
    [InlineData("uWp0d", ItemCatalog.Category.Weapons)]
    [InlineData("uWp51", ItemCatalog.Category.EnemyWeapons)]
    [InlineData("uIt0203", ItemCatalog.Category.Ammo)]
    [InlineData("uIt0301", ItemCatalog.Category.Healing)]
    [InlineData("uIt0403", ItemCatalog.Category.Treasure)]
    [InlineData("uIt0520", ItemCatalog.Category.KeyItems)]
    [InlineData("uIt0608", ItemCatalog.Category.Other)]
    public void CategoriesFollowTagsAndItemFamilies(string unit, ItemCatalog.Category expected) =>
        Assert.Equal(expected, ItemCatalog.CategoryOf(unit));
}

public class PropCatalogTests
{
    [Fact]
    public void EveryPropTypeHasATemplateLocationAndNoStageLocalModels()
    {
        var units = RE5Editor.Core.Analysis.PropCatalog.UnitClasses(null);
        Assert.Equal(81, units.Count);
        Assert.DoesNotContain("uIm", units);
        Assert.Contains("uOm1304", units);
        Assert.Contains(RE5Editor.Core.Analysis.PropCatalog.InfoClass, RE5Editor.Core.Analysis.EnemyTemplateLibrary.InfoClassesOf("uOm0886"));
        Assert.Equal("Red oil drum", RE5Editor.Core.Analysis.PropCatalog.NameOf("uOm0886"));
        Assert.True(RE5Editor.Core.Analysis.PropCatalog.CrashesGame("uOm1304"));
        Assert.False(RE5Editor.Core.Analysis.PropCatalog.CrashesGame("uOm090b_SteelBox"));
        Assert.False(RE5Editor.Core.Analysis.PropCatalog.CrashesGame("uOm1312")); // wheelchair worked in M17a
    }
}
