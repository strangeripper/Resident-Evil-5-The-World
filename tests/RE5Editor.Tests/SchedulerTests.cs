using System.Text;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

public class SchedulerTests
{
    /// <summary>Synthetic SDL v17: one float track "mFogEnd" (type 08, one key) with value 10000.</summary>
    private static byte[] Sample()
    {
        var d = new byte[0x2C + 24 + 12 + 4 + 16];
        Encoding.ASCII.GetBytes("SDL").CopyTo(d, 0);
        BitConverter.TryWriteBytes(d.AsSpan(4), (ushort)17);
        BitConverter.TryWriteBytes(d.AsSpan(6), (ushort)1);
        int keys = 0x2C + 24, vals = keys + 12, strings = vals + 4;
        BitConverter.TryWriteBytes(d.AsSpan(0x10), strings);
        d[0x2C] = 0x08; d[0x2D] = 0x0C; BitConverter.TryWriteBytes(d.AsSpan(0x2E), (ushort)1);
        BitConverter.TryWriteBytes(d.AsSpan(0x2C + 16), keys);
        BitConverter.TryWriteBytes(d.AsSpan(0x2C + 20), vals);
        BitConverter.TryWriteBytes(d.AsSpan(vals), 10000f);
        Encoding.ASCII.GetBytes("mFogEnd").CopyTo(d, strings);
        return d;
    }

    [Fact]
    public void FloatTrackIsEditedInPlaceAndNothingElseChanges()
    {
        var src = Sample();
        var sdl = new SchedulerFile(src);
        var t = Assert.Single(sdl.Editable("mFogEnd"));
        Assert.Equal(10000f, sdl.Get(t)[0]);
        sdl.Set(t, [1500f]);
        Assert.Equal(src.Length, sdl.Data.Length);
        Assert.Equal(1500f, new SchedulerFile(sdl.Data).Get(t)[0]);
        int vals = BitConverter.ToInt32(src, 0x2C + 20);
        Assert.All(Enumerable.Range(0, src.Length).Where(i => src[i] != sdl.Data[i]), i => Assert.InRange(i, vals, vals + 3));
        Assert.Throws<ArgumentException>(() => sdl.Set(t, [1f, 2f]));
        Assert.Throws<ArgumentException>(() => sdl.Set(t, [float.NaN]));
    }

    [Fact]
    public void LightingRecomputesFromTheOriginalAndUndoRestoresIt()
    {
        var src = Sample();
        var l = new StageLighting();
        l.Links.Add(new StageLighting.Link { Entry = null!, Original = src, Current = new SchedulerFile(src) });
        var cmd = new RE5Editor.Core.Editing.SetLightingCommand(l, LightingSettings.Default with { FogEnd = 500 });
        cmd.Do();
        Assert.True(l.IsModified);
        Assert.Equal(500f, l.Links[0].Current.Get(l.Links[0].Current.Editable("mFogEnd").Single())[0]);
        cmd.Undo();
        Assert.False(l.IsModified);
        Assert.Throws<ArgumentException>(() => l.Apply(LightingSettings.Default with { FogStart = 900, FogEnd = 100 }));
    }
}
