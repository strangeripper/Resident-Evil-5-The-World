using System.Buffers.Binary;
using System.Numerics;

namespace RE5Editor.Core.Stage;

/// <summary>One bone of a MOD156 skeleton (Albam mod-156.ksy "bone", 24 bytes, plus its two matrices).</summary>
/// <param name="AnimId">idx_anim_map: the id animation tracks use for this bone.</param>
/// <param name="Parent">Parent bone index, or -1 (255 on disk) for a root.</param>
/// <param name="Local">parent_space_matrices[i]: bind transform relative to the parent (row-vector convention).</param>
/// <param name="InverseBind">inverse_bind_matrices[i]: model space → bone space at bind time.</param>
public sealed record Bone(int AnimId, int Parent, Matrix4x4 Local, Matrix4x4 InverseBind);

/// <summary>Skeleton and per-vertex skin weights of a character model, plus the pose maths.</summary>
public sealed class Skeleton
{
    public required Bone[] Bones { get; init; }

    /// <summary>Model-space bone matrices for the bind pose (product of local matrices up the hierarchy).</summary>
    public Matrix4x4[] BindWorld() => World(null);

    /// <summary>
    /// Model-space bone matrices with the given local rotations (by animation id) replacing each bone's bind rotation.
    /// Translations stay at the bind values (only rotations are posed), so a pose cannot move the model off its spot.
    /// </summary>
    public Matrix4x4[] World(IReadOnlyDictionary<int, Quaternion>? rotations)
    {
        var w = new Matrix4x4[Bones.Length];
        for (int i = 0; i < Bones.Length; i++)
        {
            var b = Bones[i];
            var local = b.Local;
            if (rotations is not null && rotations.TryGetValue(b.AnimId, out var q))
                local = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(q)) * Matrix4x4.CreateTranslation(b.Local.Translation);
            w[i] = b.Parent >= 0 && b.Parent < i ? local * w[b.Parent] : local;
        }
        return w;
    }

    /// <summary>Skinning matrices: inverse bind × posed world. Identity (within rounding) for the bind pose.</summary>
    public Matrix4x4[] SkinMatrices(IReadOnlyDictionary<int, Quaternion>? rotations)
    {
        var w = World(rotations);
        for (int i = 0; i < w.Length; i++) w[i] = Bones[i].InverseBind * w[i];
        return w;
    }

    /// <summary>Parses the bones block at <paramref name="offset"/> (bones, then local and inverse-bind matrices).</summary>
    public static Skeleton Parse(ReadOnlySpan<byte> s, int offset, int count)
    {
        int matLocal = offset + count * 24, matInv = matLocal + count * 64;
        if (matInv + count * 64 > s.Length) throw new InvalidDataException("MOD bone data extends beyond end of file.");
        var bones = new Bone[count];
        for (int i = 0; i < count; i++)
        {
            int o = offset + i * 24;
            int parent = s[o + 1];
            bones[i] = new Bone(s[o], parent == 255 ? -1 : parent, Mat(s, matLocal + i * 64), Mat(s, matInv + i * 64));
        }
        return new Skeleton { Bones = bones };
    }

    private static Matrix4x4 Mat(ReadOnlySpan<byte> s, int o)
    {
        var f = new float[16];
        for (int k = 0; k < 16; k++) f[k] = BinaryPrimitives.ReadSingleLittleEndian(s[(o + k * 4)..]);
        return new Matrix4x4(f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7], f[8], f[9], f[10], f[11], f[12], f[13], f[14], f[15]);
    }

    /// <summary>
    /// Deforms <paramref name="g"/> (which must carry skin weights) with the given rotations. Returns new positions and
    /// normals; the input is not changed.
    /// </summary>
    public (Vector3[] Positions, Vector3[] Normals) Deform(MeshGeometry g, IReadOnlyDictionary<int, Quaternion>? rotations)
    {
        var m = SkinMatrices(rotations);
        var pos = new Vector3[g.Positions.Length];
        var nrm = new Vector3[g.Positions.Length];
        for (int v = 0; v < pos.Length; v++)
        {
            Vector3 p = Vector3.Zero, n = Vector3.Zero;
            float total = 0;
            for (int k = 0; k < 4; k++)
            {
                float wt = g.SkinWeights[v * 4 + k];
                int bi = g.SkinBones[v * 4 + k];
                if (wt <= 0 || bi >= m.Length) continue;
                p += Vector3.Transform(g.Positions[v], m[bi]) * wt;
                n += Vector3.TransformNormal(g.Normals[v], m[bi]) * wt;
                total += wt;
            }
            pos[v] = total > 0 ? p / total : g.Positions[v];
            nrm[v] = n.LengthSquared() > 0 ? Vector3.Normalize(n) : g.Normals[v];
        }
        return (pos, nrm);
    }
}
