using System.Numerics;
using System.Text;
using RE5Editor.Core.Stage;

namespace RE5Editor.Tests;

public class StageLightTests
{
    /// <summary>Synthetic SDL v17 with the given tracks: groups (type 02/04, no value) and one-key float/vec4 tracks.</summary>
    private static byte[] Sdl(params (byte Type, string Name, float[]? Values)[] tracks)
    {
        int table = 0x2C, keys = table + tracks.Length * 24;
        int vals = keys + tracks.Length * 12;
        int strings = vals + tracks.Sum(t => (t.Values?.Length ?? 0) * 4);
        var names = new MemoryStream();
        var nameOff = new List<int>();
        foreach (var t in tracks) { nameOff.Add((int)names.Length); var b = Encoding.ASCII.GetBytes(t.Name); names.Write(b); names.WriteByte(0); }
        var d = new byte[strings + names.Length];
        Encoding.ASCII.GetBytes("SDL").CopyTo(d, 0);
        BitConverter.TryWriteBytes(d.AsSpan(4), (ushort)17);
        BitConverter.TryWriteBytes(d.AsSpan(6), (ushort)tracks.Length);
        BitConverter.TryWriteBytes(d.AsSpan(0x10), strings);
        int v = vals;
        for (int i = 0; i < tracks.Length; i++)
        {
            int o = table + i * 24; var t = tracks[i];
            d[o] = t.Type;
            BitConverter.TryWriteBytes(d.AsSpan(o + 8), nameOff[i]);
            if (t.Values is null) continue;
            BitConverter.TryWriteBytes(d.AsSpan(o + 2), (ushort)1);
            BitConverter.TryWriteBytes(d.AsSpan(o + 16), keys + i * 12);
            BitConverter.TryWriteBytes(d.AsSpan(o + 20), v);
            foreach (var f in t.Values) { BitConverter.TryWriteBytes(d.AsSpan(v), f); v += 4; }
        }
        names.ToArray().CopyTo(d, strings);
        return d;
    }

    [Fact]
    public void ReadsLampsSpotlightsSunAndSkyFromALightLink()
    {
        var data = Sdl(
            (0x08, "mFogStart", [100f]), (0x08, "mFogEnd", [900f]), (0x07, "mFogColor", [0.5f, 0.5f, 0.5f, 1f]),
            (0x04, "Root", null),
            (0x02, "HemiSphereLight", null), (0x07, "mColor", [0.2f, 0.3f, 0.4f, 0]), (0x07, "mRevColor", [0.1f, 0.1f, 0.1f, 0]), (0x07, "mDir", [0, 1, 0, 0]),
            (0x02, "InfiniteLight", null), (0x07, "mColor", [3f, 3f, 3f, 1]), (0x07, "mDir", [0, 0.8f, 0.6f, 0]),
            (0x02, "PointLight", null), (0x07, "mColor", [2f, 1f, 1f, 1]), (0x07, "mPos", [700f, 200f, -2100f, 0]), (0x08, "mStart", [100f]), (0x08, "mEnd", [500f]),
            (0x02, "SpotLight000", null), (0x07, "mColor", [1f, 1f, 1f, 1]), (0x07, "mPos", [-10f, 400f, 90f, 0]), (0x07, "mDir", [0, -1, 0, 0]),
                (0x08, "mStart", [250f]), (0x08, "mEnd", [500f]), (0x08, "mCone", [80f]),
            (0x02, "PointLight", null), (0x07, "mColor", [1f, 1f, 1f, 1]), (0x07, "mPos", [700f, 200f, -2100f, 0]), (0x08, "mEnd", [500f]));
        var lighting = new StageLighting();
        lighting.Links.Add(new StageLighting.Link { Entry = null!, Original = data, Current = new SchedulerFile(data) });
        var rig = StageLightRig.From(lighting)!;
        var placed = rig.Placed.ToList();
        Assert.Equal(2, placed.Count); // the second lamp at the same place is kept once
        var lamp = placed.Single(l => l.Kind == StageLightKind.Point);
        Assert.Equal(new Vector3(700, 200, -2100), lamp.Position);
        Assert.Equal((100f, 500f), (lamp.Start, lamp.End));
        var spot = placed.Single(l => l.Kind == StageLightKind.Spot);
        Assert.Equal(80f, spot.Cone);
        Assert.Equal(new Vector3(0, -1, 0), spot.Direction);
        var main = rig.MainSet.ToList();
        Assert.Contains(main, l => l.Kind == StageLightKind.Sun && l.Color == new Vector3(3, 3, 3));
        Assert.Contains(main, l => l.Kind == StageLightKind.Sky && l.GroundColor == new Vector3(0.1f, 0.1f, 0.1f));
    }
}
