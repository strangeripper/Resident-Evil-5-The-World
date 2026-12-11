using System.Buffers.Binary;
using System.Numerics;
using RE5Editor.Core.Arc;

namespace RE5Editor.Core.Stage;

/// <summary>Kind of overlay mesh read from a stage archive.</summary>
public enum OverlayKind { Collision, Navigation }

/// <summary>
/// Read-only triangle mesh for viewport overlays: stage collision (rCollision, "SBC1") and the enemy navigation mesh
/// (rNavigationMesh, "NAV\0" v2). Layouts follow Albam's sbc-156.ksy / nav-156.ksy (MIT, Brachi/albam) and are checked
/// locally: every section size must add up to the exact decompressed resource size, and every face index must be in
/// range, otherwise the parse is rejected. Nothing here is written back.
/// </summary>
public sealed class OverlayMesh
{
    public required string EntryPath { get; init; }
    public required OverlayKind Kind { get; init; }
    public required Vector3[] Vertices { get; init; }
    public required int[] Indices { get; init; }
    /// <summary>Per-triangle attribute: SBC face "type" (32/64/128 seen), NAV face flags. Raw, meaning not mapped.</summary>
    public required uint[] FaceAttributes { get; init; }
    public int TriangleCount => Indices.Length / 3;

    public static IEnumerable<OverlayMesh> FromArchive(ArcArchive arc, Action<string>? log = null)
    {
        foreach (var e in arc.Entries)
        {
            OverlayMesh? m = null;
            try
            {
                if (e.TypeName == "rCollision") m = ParseSbc(e.Path, arc.Extract(e));
                else if (e.TypeName == "rNavigationMesh") m = ParseNav(e.Path, arc.Extract(e));
            }
            catch (FormatException ex) { log?.Invoke($"{e.Path}: {ex.Message}"); }
            if (m is not null) yield return m;
        }
    }

    // ---- SBC1 (collision) ----
    // Header 48 B: magic, u16 version, u16 numObjects, u16 numObjectNodes, u8, u8, u32 numBoxes, u32 numFaces,
    // u32 numVertices, bbox (6 f32). Then numBoxes * 80 B BVH nodes, numObjects * 96 B infos, numFaces * 28 B faces
    // (u16 v0,v1,v2 relative to the owning object's start_vertices), numVertices * 16 B (f32 x,y,z,w).
    public const int SbcHeader = 48, SbcNode = 80, SbcInfo = 96, SbcFace = 28, SbcVertex = 16;

    public static OverlayMesh ParseSbc(string path, byte[] d)
    {
        if (d.Length < SbcHeader || d[0] != 'S' || d[1] != 'B' || d[2] != 'C' || d[3] != '1') throw new FormatException("not SBC1");
        int numObjects = U16(d, 6);
        long numBoxes = U32(d, 12), numFaces = U32(d, 16), numVerts = U32(d, 20);
        long expected = SbcHeader + numBoxes * SbcNode + numObjects * SbcInfo + numFaces * SbcFace + numVerts * SbcVertex;
        if (expected != d.Length) throw new FormatException($"SBC sizes add up to {expected}, resource is {d.Length}");
        int infoAt = SbcHeader + (int)numBoxes * SbcNode;
        int faceAt = infoAt + numObjects * SbcInfo;
        int vertAt = faceAt + (int)numFaces * SbcFace;

        var verts = new Vector3[numVerts];
        for (int i = 0; i < numVerts; i++) verts[i] = V3(d, vertAt + i * SbcVertex);

        // Face ranges per object: info +4 start_faces, +12 start_vertices. Faces of object k run to the next object's start.
        var starts = Enumerable.Range(0, numObjects)
            .Select(k => (Face: (int)U32(d, infoAt + k * SbcInfo + 4), Vert: (int)U32(d, infoAt + k * SbcInfo + 12)))
            .OrderBy(s => s.Face).ToArray();
        var idx = new int[numFaces * 3];
        var attr = new uint[numFaces];
        int obj = 0;
        for (int f = 0; f < numFaces; f++)
        {
            while (obj + 1 < starts.Length && f >= starts[obj + 1].Face) obj++;
            int vb = starts.Length > 0 ? starts[obj].Vert : 0;
            int o = faceAt + f * SbcFace;
            for (int k = 0; k < 3; k++)
            {
                int v = vb + U16(d, o + k * 2);
                if ((uint)v >= numVerts) throw new FormatException($"SBC face {f} vertex {v} out of range");
                idx[f * 3 + k] = v;
            }
            attr[f] = U32(d, o + 12);
        }
        return new OverlayMesh { EntryPath = path, Kind = OverlayKind.Collision, Vertices = verts, Indices = idx, FaceAttributes = attr };
    }

    // ---- NAV v2 (navigation mesh) ----
    // "NAV\0", u32 version 2, u32 reserved, u32 numVertices, u32 numFaces, u32 numNodeInfos, vertices (3 f32),
    // faces: u32 index, u32, u32 flags, u32 vertsPerFace, u32 v1, v2, v3, u32 numNeighbors, neighbors * 16 B.
    public static OverlayMesh ParseNav(string path, byte[] d)
    {
        if (d.Length < 24 || d[0] != 'N' || d[1] != 'A' || d[2] != 'V' || d[3] != 0) throw new FormatException("not NAV");
        if (U32(d, 4) != 2) throw new FormatException($"NAV version {U32(d, 4)}");
        long nv = U32(d, 12), nf = U32(d, 16);
        int p = 24;
        if (p + nv * 12 > d.Length) throw new FormatException("NAV vertices exceed resource");
        var verts = new Vector3[nv];
        for (int i = 0; i < nv; i++, p += 12) verts[i] = V3(d, p);
        var idx = new int[nf * 3];
        var attr = new uint[nf];
        for (int f = 0; f < nf; f++)
        {
            if (p + 32 > d.Length) throw new FormatException("NAV faces exceed resource");
            if (U32(d, p) != f) throw new FormatException($"NAV face {f} has index {U32(d, p)}");
            attr[f] = U32(d, p + 8);
            for (int k = 0; k < 3; k++)
            {
                uint v = U32(d, p + 16 + k * 4);
                if (v >= nv) throw new FormatException($"NAV face {f} vertex {v} out of range");
                idx[f * 3 + k] = (int)v;
            }
            long nn = U32(d, p + 28);
            p += 32 + (int)nn * 16;
        }
        if (p > d.Length) throw new FormatException("NAV neighbours exceed resource");
        return new OverlayMesh { EntryPath = path, Kind = OverlayKind.Navigation, Vertices = verts, Indices = idx, FaceAttributes = attr };
    }

    private static ushort U16(byte[] d, int o) => BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(o));
    private static uint U32(byte[] d, int o) => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(o));
    private static Vector3 V3(byte[] d, int o) => new(
        BinaryPrimitives.ReadSingleLittleEndian(d.AsSpan(o)),
        BinaryPrimitives.ReadSingleLittleEndian(d.AsSpan(o + 4)),
        BinaryPrimitives.ReadSingleLittleEndian(d.AsSpan(o + 8)));
}

/// <summary>
/// Height queries on the navigation mesh (where enemies can walk). Brute force over triangles (≈1–2k per map).
/// </summary>
public sealed class NavMeshQuery(OverlayMesh nav)
{
    public OverlayMesh Mesh { get; } = nav.Kind == OverlayKind.Navigation ? nav : throw new ArgumentException("Not a navigation mesh.");

    /// <summary>All navmesh surface heights directly above or below (x, z).</summary>
    public IEnumerable<float> HeightsAt(float x, float z)
    {
        var v = Mesh.Vertices; var idx = Mesh.Indices;
        for (int t = 0; t < idx.Length; t += 3)
        {
            Vector3 a = v[idx[t]], b = v[idx[t + 1]], c = v[idx[t + 2]];
            float d = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
            if (MathF.Abs(d) < 1e-6f) continue;
            float l1 = ((b.Z - c.Z) * (x - c.X) + (c.X - b.X) * (z - c.Z)) / d;
            float l2 = ((c.Z - a.Z) * (x - c.X) + (a.X - c.X) * (z - c.Z)) / d;
            float l3 = 1 - l1 - l2;
            const float eps = -1e-4f;
            if (l1 >= eps && l2 >= eps && l3 >= eps) yield return l1 * a.Y + l2 * b.Y + l3 * c.Y;
        }
    }

    /// <summary>The walkable surface at (x, z) closest in height to <paramref name="nearY"/>, or null if (x, z) is off the mesh.</summary>
    public float? SurfaceNear(float x, float z, float nearY)
    {
        float? best = null;
        foreach (var h in HeightsAt(x, z))
            if (best is null || MathF.Abs(h - nearY) < MathF.Abs(best.Value - nearY)) best = h;
        return best;
    }

    /// <summary>
    /// The walkable point nearest to <paramref name="p"/>, preferring the same level: height differences count three
    /// times as much as horizontal ones, so a spot on the floor you are on wins over one on the floor above or below.
    /// </summary>
    public Vector3? NearestPoint(Vector3 p)
    {
        var v = Mesh.Vertices; var idx = Mesh.Indices;
        Vector3? best = null; float bestCost = float.MaxValue;
        for (int t = 0; t < idx.Length; t += 3)
        {
            var q = ClosestOnTriangle(p, v[idx[t]], v[idx[t + 1]], v[idx[t + 2]]);
            float dx = q.X - p.X, dz = q.Z - p.Z, dy = (q.Y - p.Y) * 3;
            float cost = dx * dx + dz * dz + dy * dy;
            if (cost < bestCost) { bestCost = cost; best = q; }
        }
        return best;
    }

    /// <summary>Closest point on triangle abc to p (Ericson, Real-Time Collision Detection, 5.1.5).</summary>
    public static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return a;
        Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
        Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
        float den = 1 / (va + vb + vc);
        return a + ab * (vb * den) + ac * (vc * den);
    }

    /// <summary>True when the point lies on the navmesh within <paramref name="tolerance"/> units vertically.</summary>
    public bool IsOnMesh(Vector3 p, float tolerance = 150) => SurfaceNear(p.X, p.Z, p.Y) is { } h && MathF.Abs(h - p.Y) <= tolerance;
}
