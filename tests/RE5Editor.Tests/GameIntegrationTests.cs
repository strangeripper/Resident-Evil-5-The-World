using RE5Editor.Core.Arc;
using RE5Editor.Core.Integrity;
using RE5Editor.Core.Stage;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Tests;

/// <summary>
/// Optional tests against the locally installed game. They pass trivially (and say so) when the game is absent.
/// Set RE5_GAME_DIR to override the default Steam path. Game files are only read.
/// </summary>
public class GameIntegrationTests
{
    private static string? ArchivePath(string stage)
    {
        string root = Environment.GetEnvironmentVariable("RE5_GAME_DIR") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";
        string p = Path.Combine(root, "nativePC_MT", "Image", "Archive", stage + ".arc");
        if (!File.Exists(p)) return null;
        // Only run against the unmodified Steam archive (a test build may be installed while testing in game).
        if (stage == "s400" && RE5Editor.Core.Integrity.ArcIntegrity.Sha256File(p) != OriginalS400) return null;
        return p;
    }

    private const string OriginalS400 = "BF9D1808947B93116864FD144CCA9FA7AB8FD4CC0D6AD6DB625D501CE4439EA2";

    [Fact]
    public void S400RebuildIsByteIdentical()
    {
        if (ArchivePath("s400") is not { } path) return;
        var bytes = File.ReadAllBytes(path);
        var arc = ArcArchive.Parse(bytes);
        Assert.Equal(bytes, ArcWriter.Build(arc.Entries.Select(e => ArcWriteEntry.Preserve(arc, e)).ToList()));
    }

    [Fact]
    public void S400XfsResourcesRoundTrip()
    {
        if (ArchivePath("s400") is not { } path) return;
        var arc = ArcArchive.Open(path);
        int n = 0;
        foreach (var e in arc.Entries)
        {
            var d = arc.Extract(e);
            if (!XfsDocument.IsXfs(d)) continue;
            Assert.Equal(d, XfsDocument.Parse(d).Serialize());
            n++;
        }
        Assert.True(n >= 80);
    }

    [Fact]
    public void S400EnemyLandmarksMatchCommunityNotes()
    {
        if (ArchivePath("s400") is not { } path) return;
        var stage = StageDocument.Open(path, "s400");
        var em00 = stage.Entities.Where(e => e.Variant == "merce" && e.GroupName == "s400_em00").OrderBy(e => e.RecordIndex).ToList();
        Assert.Equal(12, em00.Count);                       // StartEmSet lists 12 records (mNo0=0, mNo1=0..11)
        Assert.All(em00, e => Assert.True(e.SpawnsAtStart));
        Assert.Equal("uEm62", em00[10].UnitClass);          // 11th em00 entry is the chicken (FluffyQuack)
        Assert.Equal(-200f, em00[10].Position.Y, 0.5f);     // ...in the sewers: lowest level of the map
        Assert.Equal(350f, em00[1].Position.Y, 0.5f);       // 2nd entry: rooftop
        Assert.Equal(800f, em00[0].Info.GetInteger("mLife")!.Value);
        // Every original enemy has zero pitch and roll (supports validator rule U001).
        Assert.All(stage.Entities.Where(e => e.Kind == EntityKind.Enemy), e => { Assert.Equal(0f, e.Angle.X); Assert.Equal(0f, e.Angle.Z); });
    }

    [Fact]
    public void S400GeometryDecodes()
    {
        if (ArchivePath("s400") is not { } path) return;
        var stage = StageDocument.Open(path, "s400");
        var meshes = stage.LoadGeometry();
        Assert.True(meshes.Count >= 40);
        Assert.True(meshes.Sum(m => m.Triangles.Length / 3) > 100_000);
        Assert.Empty(stage.Warnings);
    }

    [Fact]
    public void EverySpawnGroupHasAnActivationArea()
    {
        foreach (var id in new[] { "s401", "s402", "s403", "s404", "s405", "s406", "s407" })
        {
            if (ArchivePath(id) is not { } path) continue;
            var stage = StageDocument.Open(path, id);
            var areas = TriggerAreas.FromArchive(stage.Archive);
            foreach (var g in stage.SpawnGroups.Where(g => g.Variant == "merce"))
                Assert.Contains(areas, a => a.Variant == "merce" && a.TaskType == 6 && a.Fsms.Contains(g.FsmName));
        }
    }
}
