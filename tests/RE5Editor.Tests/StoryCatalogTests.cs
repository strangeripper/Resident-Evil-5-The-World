using RE5Editor.Core.Game;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

public class StoryCatalogTests
{
    [Fact]
    public void EveryMapListedOnceWithAName()
    {
        Assert.Equal(StoryCatalog.Maps.Count, StoryCatalog.Maps.Select(m => m.Id).Distinct().Count());
        Assert.All(StoryCatalog.Maps, m => { Assert.Matches(@"^s[1-8]\d\d$", m.Id); Assert.False(string.IsNullOrWhiteSpace(m.Area)); Assert.False(string.IsNullOrWhiteSpace(m.Evidence)); });
        Assert.Equal("1-1  Public Assembly", StoryCatalog.Label(StoryCatalog.Find("s114")!));
        // Every name comes from the game's own area list (2026-12-11): none is a guess any more.
        Assert.All(StoryCatalog.Maps, m => Assert.DoesNotContain("(likely)", StoryCatalog.Label(m)));
        Assert.Equal("6-3  Inside the Bomber", StoryCatalog.Label(StoryCatalog.Find("s506")!));
        Assert.Equal("3-3  Oil Field: Dock", StoryCatalog.Label(StoryCatalog.Find("s205")!));
    }

    [Fact]
    public void DecodesDxt1Block()
    {
        // One 4x4 DXT1 block: color0 = pure red (0xF800), color1 = pure blue (0x001F), all pixels index 1 (blue).
        byte[] block = [0x00, 0xF8, 0x1F, 0x00, 0x55, 0x55, 0x55, 0x55];
        var tex = new TexFile { Width = 4, Height = 4, Format = TexFormat.Dxt1, FourCC = "DXT1", ImageCount = 1, Mips = [block] };
        var bgra = DxtDecoder.DecodeBgra(tex);
        Assert.Equal(64, bgra.Length);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, bgra[..4]);
    }
}
