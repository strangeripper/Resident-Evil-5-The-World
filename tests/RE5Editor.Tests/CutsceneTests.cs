using System.Numerics;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

public class CutsceneTests
{
    [Fact]
    public void ReadsCameraShots()
    {
        // LCM: magic, u16 1, u16 256, 256 shot offsets; one shot of 2 frames.
        var d = new byte[8 + 1024 + 28 + 48];
        "LCM\0"u8.CopyTo(d);
        BitConverter.GetBytes((ushort)1).CopyTo(d, 4); BitConverter.GetBytes((ushort)256).CopyTo(d, 6);
        int rec = 8 + 1024, eye = rec + 28, tgt = eye + 24;
        BitConverter.GetBytes(rec).CopyTo(d, 8);
        BitConverter.GetBytes(2).CopyTo(d, rec); BitConverter.GetBytes(2.35f).CopyTo(d, rec + 8);
        BitConverter.GetBytes(eye).CopyTo(d, rec + 12); BitConverter.GetBytes(tgt).CopyTo(d, rec + 16);
        float[] v = [1, 2, 3, 4, 5, 6, 10, 20, 30, 40, 50, 60];
        for (int i = 0; i < v.Length; i++) BitConverter.GetBytes(v[i]).CopyTo(d, eye + i * 4);
        var shots = Cutscene.ParseCamera(d);
        var s = Assert.Single(shots);
        Assert.Equal(2, s.Frames);
        Assert.Equal(new Vector3(1, 2, 3), s.EyeStart);
        Assert.Equal(new Vector3(4, 5, 6), s.EyeEnd);
        Assert.Equal(new Vector3(40, 50, 60), s.TargetEnd);
        Assert.Throws<InvalidDataException>(() => Cutscene.ParseCamera(new byte[100]));
    }

    [Fact]
    public void FindsDxt1PunchThrough()
    {
        byte[] opaque = [0x00, 0xF8, 0x1F, 0x00, 0xFF, 0xFF, 0xFF, 0xFF];       // c0 > c1: four colours, no transparency
        byte[] cutout = [0x1F, 0x00, 0x00, 0xF8, 0x00, 0x00, 0x00, 0xC0];       // c0 <= c1 and one pixel uses index 3
        TexFile T(byte[] b) => new() { Width = 4, Height = 4, Format = TexFormat.Dxt1, FourCC = "DXT1", ImageCount = 1, Mips = [b] };
        Assert.False(T(opaque).HasPunchThrough);
        Assert.True(T(cutout).HasPunchThrough);
        Assert.True(StageDocument.IsSkyTexture(@"stage\s200\scr\scr03\Y_SORA2B_KUMORI_BM"));
        Assert.False(StageDocument.IsSkyTexture(@"stage\s200\scr\scr01\s200_mizubejimen_BM"));
    }
}
