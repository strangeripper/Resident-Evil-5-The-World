using System.Buffers.Binary;
using System.Numerics;
using RE5Editor.Core.Stage;
using Xunit;

namespace RE5Editor.Tests;

/// <summary>Synthetic MOD 156 and TEX files built in memory; no game data.</summary>
public class ModelTests
{
    private static byte[] Tex(int mips, int images, string fourCc, int w, int h)
    {
        int table = 0x28 + mips * images * 4, size = table;
        var offs = new List<int>();
        for (int m = 0, mw = w, mh = h; m < mips; m++, mw = Math.Max(1, mw / 2), mh = Math.Max(1, mh / 2))
        { offs.Add(size); size += TexFile.MipSize(fourCc == "DXT1" ? TexFormat.Dxt1 : TexFormat.Dxt5, mw, mh); }
        var d = new byte[size];
        "TEX\0"u8.CopyTo(d);
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(4), 0x70);
        d[8] = (byte)mips; d[9] = (byte)images;
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(12), (ushort)w);
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(14), (ushort)h);
        System.Text.Encoding.ASCII.GetBytes(fourCc).CopyTo(d, 20);
        for (int i = 0; i < 3; i++) BinaryPrimitives.WriteSingleLittleEndian(d.AsSpan(0x18 + i * 4), 0.5f);
        for (int i = 0; i < offs.Count; i++) BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(0x28 + i * 4), (uint)offs[i]);
        return d;
    }

    [Fact]
    public void Tex_ParsesDxtMipChain()
    {
        var t = TexFile.Parse(Tex(3, 1, "DXT1", 8, 4));
        Assert.Equal(TexFormat.Dxt1, t.Format);
        Assert.Equal((8, 4), (t.Width, t.Height));
        Assert.Equal([16, 8, 8], t.Mips.Select(m => m.Length));
        Assert.Equal(new Vector3(0.5f), t.ColorScale);
        Assert.False(t.HasAlpha);
        Assert.True(TexFile.Parse(Tex(1, 1, "DXT5", 4, 4)).HasAlpha);
    }

    [Fact]
    public void Tex_CubeMapsAreParsedWithoutMips_AndTruncationIsRejected()
    {
        Assert.Empty(TexFile.Parse(Tex(1, 6, "DXT1", 4, 4)).Mips);
        var d = Tex(2, 1, "DXT1", 8, 8);
        Assert.Throws<InvalidDataException>(() => TexFile.Parse(d[..^4]));
        Assert.Throws<InvalidDataException>(() => TexFile.Parse([1, 2, 3]));
    }

    /// <summary>Skinned MOD with three meshes: group 1 (kept), group 11 (variant of part 1, dropped), group 2 at LOD 2 (dropped).</summary>
    private static byte[] SkinnedMod()
    {
        const int offMat = 0xA0, offMesh = offMat + 64 + 160, offVb = offMesh + 3 * 52, offIb = offVb + 9 * 32;
        var d = new byte[offIb + 9 * 2 + 8];
        var s = d.AsSpan();
        "MOD\0"u8.CopyTo(s); d[4] = 156;
        BinaryPrimitives.WriteUInt16LittleEndian(s[6..], 1);   // bones
        BinaryPrimitives.WriteUInt16LittleEndian(s[8..], 3);   // meshes
        BinaryPrimitives.WriteUInt16LittleEndian(s[10..], 1);  // materials
        BinaryPrimitives.WriteUInt32LittleEndian(s[12..], 9);  // vertices
        BinaryPrimitives.WriteUInt32LittleEndian(s[16..], 9);  // indices
        BinaryPrimitives.WriteUInt32LittleEndian(s[24..], 9 * 32);
        BinaryPrimitives.WriteUInt32LittleEndian(s[32..], 1);  // textures
        BinaryPrimitives.WriteUInt32LittleEndian(s[52..], offMat);
        BinaryPrimitives.WriteUInt32LittleEndian(s[56..], offMesh);
        BinaryPrimitives.WriteUInt32LittleEndian(s[60..], offVb);
        BinaryPrimitives.WriteUInt32LittleEndian(s[68..], offIb);
        float[] bb = [-10, 0, -10, 0, 10, 20, 10, 0];
        for (int i = 0; i < 8; i++) BinaryPrimitives.WriteSingleLittleEndian(s[(0x60 + i * 4)..], bb[i]);
        System.Text.Encoding.ASCII.GetBytes(@"pawn\test\body_BM").CopyTo(d, offMat);
        BinaryPrimitives.WriteUInt32LittleEndian(s[(offMat + 64)..], 0u << 27);      // vtype 0 = vf_skin
        BinaryPrimitives.WriteUInt32LittleEndian(s[(offMat + 64 + 24)..], 1);       // basemap = texture 1
        (ushort Group, byte Lod)[] meshes = [(1, 1), (11, 1), (2, 2)];
        for (int m = 0; m < 3; m++)
        {
            int mo = offMesh + m * 52;
            BinaryPrimitives.WriteUInt16LittleEndian(s[mo..], meshes[m].Group);
            d[mo + 5] = meshes[m].Lod; d[mo + 8] = 32;
            BinaryPrimitives.WriteUInt32LittleEndian(s[(mo + 28)..], (uint)(m * 3)); // index start
            BinaryPrimitives.WriteUInt32LittleEndian(s[(mo + 32)..], 3);             // index count
            BinaryPrimitives.WriteUInt32LittleEndian(s[(mo + 36)..], (uint)(m * 3)); // vertex base
            for (int k = 0; k < 3; k++) BinaryPrimitives.WriteUInt16LittleEndian(s[(offIb + (m * 3 + k) * 2)..], (ushort)k);
        }
        short[][] q = [[0, 0, 0], [32767, 0, 0], [0, 32767, 32767]];
        for (int v = 0; v < 9; v++)
        {
            int p = offVb + v * 32;
            for (int c = 0; c < 3; c++) BinaryPrimitives.WriteInt16LittleEndian(s[(p + c * 2)..], q[v % 3][c]);
            BinaryPrimitives.WriteHalfLittleEndian(s[(p + 24)..], (Half)0.25f);
            BinaryPrimitives.WriteHalfLittleEndian(s[(p + 26)..], (Half)0.75f);
        }
        return d;
    }

    [Fact]
    public void Mod_SkinnedPositionsAreDequantisedToTheBoundingBox()
    {
        var g = Mod156.Read("t", SkinnedMod(), out _);
        Assert.Equal(3, g.Positions.Length);
        Assert.Equal(new Vector3(-10, 0, -10), g.Positions[0]);
        Assert.Equal(new Vector3(10, 0, -10), g.Positions[1]);
        Assert.Equal(new Vector3(-10, 20, 10), g.Positions[2]);
        Assert.Equal(new Vector2(0.25f, 0.75f), g.Uv0[0]);
    }

    [Fact]
    public void Mod_KeepsOneVariantPerPartAndHighestDetailOnly()
    {
        var g = Mod156.Read("t", SkinnedMod(), out _);
        var sub = Assert.Single(g.SubMeshes);
        Assert.Equal(@"pawn\test\body_BM", sub.BaseMap);
        Assert.Equal(3, sub.IndexCount);
        Assert.Equal(0, sub.VertexType);
    }
}

public class OverlayTests
{
    [Fact]
    public void SbcRejectsSizeMismatchAndReadsFaces()
    {
        // header(48) + 1 node(80) + 1 info(96) + 1 face(28) + 3 vertices(48)
        var d = new byte[48 + 80 + 96 + 28 + 48];
        "SBC1"u8.CopyTo(d);
        BitConverter.GetBytes((ushort)1).CopyTo(d, 6);   // objects
        BitConverter.GetBytes(1u).CopyTo(d, 12);         // boxes
        BitConverter.GetBytes(1u).CopyTo(d, 16);         // faces
        BitConverter.GetBytes(3u).CopyTo(d, 20);         // vertices
        int face = 48 + 80 + 96, vert = face + 28;
        BitConverter.GetBytes((ushort)0).CopyTo(d, face); BitConverter.GetBytes((ushort)1).CopyTo(d, face + 2); BitConverter.GetBytes((ushort)2).CopyTo(d, face + 4);
        BitConverter.GetBytes(64u).CopyTo(d, face + 12);
        BitConverter.GetBytes(5f).CopyTo(d, vert + 16);
        var m = RE5Editor.Core.Stage.OverlayMesh.ParseSbc("x", d);
        Assert.Equal(1, m.TriangleCount);
        Assert.Equal([0, 1, 2], m.Indices);
        Assert.Equal(64u, m.FaceAttributes[0]);
        Assert.Equal(5f, m.Vertices[1].X);
        Assert.Throws<FormatException>(() => RE5Editor.Core.Stage.OverlayMesh.ParseSbc("x", d[..^4]));
    }

    [Fact]
    public void NavReadsFacesAndSkipsNeighbours()
    {
        var w = new List<byte>();
        void U(uint v) => w.AddRange(BitConverter.GetBytes(v));
        void F(float v) => w.AddRange(BitConverter.GetBytes(v));
        w.AddRange("NAV\0"u8.ToArray()); U(2); U(0); U(3); U(1); U(0);
        for (int i = 0; i < 9; i++) F(i);
        U(0); U(0); U(0x800); U(3); U(0); U(1); U(2); U(1); U(7); U(0); U(0); F(1f);
        var m = RE5Editor.Core.Stage.OverlayMesh.ParseNav("n", w.ToArray());
        Assert.Equal(1, m.TriangleCount);
        Assert.Equal(0x800u, m.FaceAttributes[0]);
        w[24 + 36 + 20] = 9; // vertex index out of range
        Assert.Throws<FormatException>(() => RE5Editor.Core.Stage.OverlayMesh.ParseNav("n", w.ToArray()));
    }
}

public class NavQueryTests
{
    [Fact]
    public void PicksSurfaceClosestInHeight()
    {
        var mesh = new RE5Editor.Core.Stage.OverlayMesh
        {
            EntryPath = "n", Kind = RE5Editor.Core.Stage.OverlayKind.Navigation,
            Vertices = [new(0, 0, 0), new(100, 0, 0), new(0, 0, 100), new(0, 300, 0), new(100, 300, 0), new(0, 300, 100)],
            Indices = [0, 1, 2, 3, 4, 5], FaceAttributes = [0, 0],
        };
        var q = new RE5Editor.Core.Stage.NavMeshQuery(mesh);
        Assert.Equal(0f, q.SurfaceNear(10, 10, 50));
        Assert.Equal(300f, q.SurfaceNear(10, 10, 250));
        Assert.Null(q.SurfaceNear(90, 90, 0));
        Assert.True(q.IsOnMesh(new(10, 20, 10)));
        Assert.False(q.IsOnMesh(new(10, 1000, 10)));
    }
}

public class PoseTests
{
    private static RE5Editor.Core.Stage.Skeleton TwoBones()
    {
        var l0 = System.Numerics.Matrix4x4.CreateTranslation(0, 100, 0);
        var l1 = System.Numerics.Matrix4x4.CreateTranslation(0, 50, 0);
        System.Numerics.Matrix4x4.Invert(l0, out var i0);
        System.Numerics.Matrix4x4.Invert(l1 * l0, out var i1);
        return new RE5Editor.Core.Stage.Skeleton { Bones = [new(0, -1, l0, i0), new(7, 0, l1, i1)] };
    }

    [Fact]
    public void BindPoseLeavesVerticesInPlaceAndRotationBendsChild()
    {
        var sk = TwoBones();
        var g = new RE5Editor.Core.Stage.MeshGeometry
        {
            Name = "t", Positions = [new(0, 200, 0)], Normals = [System.Numerics.Vector3.UnitX], Triangles = [],
            SkinBones = [1, 0, 0, 0], SkinWeights = [1, 0, 0, 0],
        };
        var (bind, _) = sk.Deform(g, null);
        Assert.True(System.Numerics.Vector3.Distance(new(0, 200, 0), bind[0]) < 1e-3f);
        // Rotate bone 7 by 90° about Z: the vertex 50 units above the joint at y=150 swings to x = -50.
        var q = System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitZ, MathF.PI / 2);
        var (posed, _) = sk.Deform(g, new Dictionary<int, System.Numerics.Quaternion> { [7] = q });
        Assert.True(System.Numerics.Vector3.Distance(new(-50, 150, 0), posed[0]) < 1e-3f, posed[0].ToString());
    }

    [Fact]
    public void LmtFirstFrameRotationsDecodeAllSupportedBufferTypes()
    {
        var w = new List<byte>();
        void U16(int v) => w.AddRange(BitConverter.GetBytes((ushort)v));
        void U32(uint v) => w.AddRange(BitConverter.GetBytes(v));
        void F(float v) => w.AddRange(BitConverter.GetBytes(v));
        w.AddRange("LMT\0"u8.ToArray()); U16(51); U16(1); U32(12);          // header + one motion at 12
        U32(28); U32(3); U32(10); U32(0);                                   // ofs_frame 28, 3 tracks, 10 frames
        while (w.Count < 28) w.Add(0);
        int data = 28 + 3 * 32;
        // track 0: type 4 (x,y,z f32), anim 1; track 1: type 6 (14-bit), anim 2; track 2: no data, reference, anim 3
        w.Add(4); w.Add(0); w.Add(0); w.Add(1); F(1); U32(12); U32((uint)data); F(0); F(0); F(0); F(1);
        w.Add(6); w.Add(0); w.Add(0); w.Add(2); F(1); U32(8); U32((uint)data + 12); F(0); F(0); F(0); F(1);
        w.Add(4); w.Add(0); w.Add(0); w.Add(3); F(1); U32(0); U32(0); F(0); F(1); F(0); F(0);
        F(0); F(0); F(0.6f);                                                // track 0: z = 0.6 -> w = 0.8
        ulong v14 = 4096UL | (4096UL << 42);                                // w = 1, x = 1 (both 4096/4096)
        w.AddRange(BitConverter.GetBytes(v14));
        var bytes = w.ToArray();
        var lmt = RE5Editor.Core.Stage.LmtFile.Parse(bytes);
        var r = RE5Editor.Core.Stage.LmtFile.FirstFrameRotations(bytes, lmt.Motions[0]!);
        Assert.Equal(0.8f, r[1].W, 3); Assert.Equal(0.6f, r[1].Z, 3);
        Assert.Equal(MathF.Sqrt(0.5f), r[2].W, 3); Assert.Equal(MathF.Sqrt(0.5f), r[2].X, 3);
        Assert.Equal(1f, r[3].Y, 3);
        bytes[4] = 52;
        Assert.Throws<InvalidDataException>(() => RE5Editor.Core.Stage.LmtFile.Parse(bytes));
    }
}

public class DensityTests
{
    [Fact]
    public void DensityPeaksWhereEnemiesAre()
    {
        var mesh = new RE5Editor.Core.Stage.OverlayMesh
        {
            EntryPath = "n", Kind = RE5Editor.Core.Stage.OverlayKind.Navigation, FaceAttributes = [0, 0],
            Vertices = [new(0, 0, 0), new(100, 0, 0), new(0, 0, 100), new(5000, 0, 0), new(5100, 0, 0), new(5000, 0, 100)],
            Indices = [0, 1, 2, 3, 4, 5],
        };
        var d = RE5Editor.Core.Analysis.Density.PerTriangle(mesh, [new(30, 0, 30), new(40, 0, 20)]);
        Assert.True(d[0] > 1.5f);
        Assert.Equal(0f, d[1]);
        Assert.Equal([5, 0], RE5Editor.Core.Analysis.Density.Bands(d, 6));
    }
}
