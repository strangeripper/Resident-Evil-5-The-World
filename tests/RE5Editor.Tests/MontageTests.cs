using RE5Editor.Core.Stage;
using Xunit;

namespace RE5Editor.Tests;

/// <summary>MTG skin tables (docs/FILE_FORMATS.md, MTG), synthetic bytes.</summary>
public class MontageTests
{
    private static byte[] Build((ushort Group, ushort Slot, uint Mask)[] groups, byte[][] skins)
    {
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        int off = 24 + groups.Length * 8;
        w.Write(0x0047544Du); w.Write(2u); w.Write((uint)groups.Length); w.Write((uint)skins.Length); w.Write(24u); w.Write((uint)off);
        foreach (var g in groups) { w.Write(g.Group); w.Write(g.Slot); w.Write(g.Mask); }
        foreach (var s in skins) { var c = new byte[16]; s.CopyTo(c, 0); w.Write(c); w.Write(1.0f); }
        return ms.ToArray();
    }

    [Fact]
    public void Group_is_shown_when_the_skins_choice_bit_is_in_its_mask()
    {
        // slot 1: group 10 for choice 0, group 11 for choice 1 or 2.
        var t = MontageTable.Parse(Build([(10, 1, 0b001), (11, 1, 0b110)], [[0, 0], [0, 1], [0, 2]]));
        Assert.Equal(3, t.Skins.Count);
        Assert.True(t.Shows(0, 10)); Assert.False(t.Shows(0, 11));
        Assert.False(t.Shows(1, 10)); Assert.True(t.Shows(1, 11));
        Assert.True(t.Shows(2, 11));
        Assert.True(t.Shows(0, 99)); // groups not in the table are always shown
    }

    [Fact]
    public void Blank_placeholder_skins_are_not_usable()
    {
        var t = MontageTable.Parse(Build([(10, 1, 1)], [[0, 0], [0, 0x1F]]));
        Assert.Equal([0], t.UsableSkins.Select(k => k.Index));
    }

    [Fact]
    public void Bad_magic_or_sizes_are_rejected()
    {
        var d = Build([(10, 1, 1)], [[0, 0]]);
        var bad = d.ToArray(); bad[0] = 0;
        Assert.ThrowsAny<Exception>(() => MontageTable.Parse(bad));
        Assert.ThrowsAny<Exception>(() => MontageTable.Parse(d[..^4]));
    }
}
