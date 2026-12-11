using RE5Editor.Core.Project;

namespace RE5Editor.Tests;

public class ModWorkspaceTests
{
    [Fact]
    public void SavesAndLoadsManyMaps()
    {
        var ws = new ModWorkspace { Name = "Test mod", Author = "me" };
        ws.Maps["s114"] = new EditorProject { StageId = "s114", Overrides = [new EntityOverride { Id = "a#1", UnitClass = "uEm01", Position = [1, 2, 3], Angle = [0, 0, 0], Fields = new() { ["mLife"] = "200" } }] };
        ws.Maps["s400"] = new EditorProject { StageId = "s400", Kills = [new KillOverride { Id = "k#0", Kills = 5 }] };
        string path = Path.Combine(Path.GetTempPath(), $"ws_{Guid.NewGuid():N}.re5mod");
        try
        {
            ws.Save(path);
            var back = ModWorkspace.Load(path);
            Assert.Equal("Test mod", back.Name);
            Assert.Equal(["s114", "s400"], back.Maps.Keys);
            Assert.Equal("200", back.Maps["S114"].Overrides[0].Fields!["mLife"]);
            Assert.Equal(5, back.Maps["s400"].Kills[0].Kills);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void EmptyProjectIsEmpty()
    {
        Assert.True(ModWorkspace.IsEmpty(new EditorProject()));
        Assert.False(ModWorkspace.IsEmpty(new EditorProject { Lighting = new LightingOverride() }));
    }
}
