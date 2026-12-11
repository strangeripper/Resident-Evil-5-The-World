using RE5Editor.Core.Analysis;
using RE5Editor.Core.Arc;

namespace RE5Editor.Tests;

public class ModConflictTests
{
    private static byte[] Arc(params (string Path, byte[] Data)[] es) =>
        ArcWriter.Build(es.Select(e => new ArcWriteEntry { Path = e.Path, TypeHash = ResourceTypes.Layout, Data = e.Data }).ToList());

    [Fact]
    public void FindsChangesAndOverlaps()
    {
        using var tmp = new TempDir();
        var original = ArcArchive.Parse(Arc((@"s\a", [1]), (@"s\b", [2]), (@"s\c", [3])));
        string m1 = Path.Combine(tmp.Path, "m1.arc"), m2 = Path.Combine(tmp.Path, "m2.arc"), bad = Path.Combine(tmp.Path, "bad.arc");
        File.WriteAllBytes(m1, Arc((@"s\a", [9]), (@"s\b", [2]), (@"s\c", [3]), (@"s\d", [4])));
        File.WriteAllBytes(m2, Arc((@"s\a", [8]), (@"s\b", [2])));
        File.WriteAllBytes(bad, [1, 2, 3]);
        string keyB = $@"s\b|{ResourceTypes.Layout:X8}";
        var r = ModConflicts.Compare(original, [("m1", m1), ("m2", m2), ("bad", bad)], [keyB]);

        Assert.Contains(r.Changes, c => c is { Mod: "m1", Kind: ModConflicts.Change.Added });
        Assert.Contains(r.Changes, c => c is { Mod: "m2", Kind: ModConflicts.Change.Removed });
        Assert.DoesNotContain(r.Changes, c => c.Resource == keyB);
        Assert.Equal(["m1", "m2"], r.Conflicts[$@"s\a|{ResourceTypes.Layout:X8}"]);
        Assert.False(r.Conflicts.ContainsKey(keyB)); // only this project touches b
        Assert.Single(r.Skipped);
        Assert.Contains("CONFLICTS", ModConflicts.Format(r));
    }
}
