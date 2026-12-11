using System.Buffers.Binary;
using System.Numerics;

namespace RE5Editor.Core.Stage;

/// <summary>One animation track (Albam lmt.ksy track51, 32 bytes).</summary>
public sealed record LmtTrack(int BufferType, int Usage, int JointType, int AnimId, float Weight, int DataOffset, int DataLength, Vector4 Reference);

/// <summary>One motion (Albam lmt.ksy block_header51).</summary>
public sealed record LmtMotion(int Index, int FrameCount, int LoopFrame, IReadOnlyList<LmtTrack> Tracks);

/// <summary>
/// MT Framework motion list, version 51 (RE5, resource type 0x76820D81). Layout from Albam lmt.ksy / keyframes.py
/// (MIT, Brachi/albam), checked locally: every track's data range must lie inside the file.
/// Only the first key of each rotation track is decoded (a still pose per motion); playback is not implemented.
/// </summary>
public sealed class LmtFile
{
    public required int Version { get; init; }
    /// <summary>Motions by slot; null for unused slots (offset 0).</summary>
    public required IReadOnlyList<LmtMotion?> Motions { get; init; }

    public static LmtFile Parse(byte[] d)
    {
        if (d.Length < 8 || d[0] != 'L' || d[1] != 'M' || d[2] != 'T' || d[3] != 0) throw new InvalidDataException("Not an LMT file.");
        int version = U16(d, 4), count = U16(d, 6);
        if (version != 51) throw new InvalidDataException($"LMT version {version} is not supported (RE5 uses 51).");
        if (8 + count * 4 > d.Length) throw new InvalidDataException("LMT block table extends beyond end of file.");
        var motions = new LmtMotion?[count];
        for (int i = 0; i < count; i++)
        {
            int at = (int)U32(d, 8 + i * 4);
            if (at == 0) continue;
            if (at + 16 > d.Length) throw new InvalidDataException($"LMT motion {i} header out of range.");
            int ofsFrame = (int)U32(d, at), numTracks = (int)U32(d, at + 4), numFrames = (int)U32(d, at + 8), loop = (int)U32(d, at + 12);
            if (ofsFrame < 0 || numTracks < 0 || (long)ofsFrame + numTracks * 32L > d.Length) throw new InvalidDataException($"LMT motion {i} tracks out of range.");
            var tracks = new LmtTrack[numTracks];
            for (int t = 0; t < numTracks; t++)
            {
                int o = ofsFrame + t * 32;
                int len = (int)U32(d, o + 8), ofs = (int)U32(d, o + 12);
                if (len < 0 || (len > 0 && (ofs < 0 || (long)ofs + len > d.Length))) throw new InvalidDataException($"LMT motion {i} track {t} data out of range.");
                tracks[t] = new LmtTrack(d[o], d[o + 1], d[o + 2], d[o + 3], F(d, o + 4), ofs, len,
                    new Vector4(F(d, o + 16), F(d, o + 20), F(d, o + 24), F(d, o + 28)));
            }
            motions[i] = new LmtMotion(i, numFrames, loop, tracks);
        }
        return new LmtFile { Version = version, Motions = motions };
    }

    /// <summary>
    /// First-frame local rotations by animation id for one motion (usage 0 = local rotation). Buffer types decoded:
    /// 4 (x,y,z f32, w rebuilt), 6 (14-bit w,z,y,x), 7 (7-bit w,z,y,x); a track without data uses its reference value
    /// (x,y,z,w). Other buffer types are left out, so those bones keep their bind rotation.
    /// </summary>
    public static Dictionary<int, Quaternion> FirstFrameRotations(byte[] d, LmtMotion motion)
    {
        var r = new Dictionary<int, Quaternion>();
        foreach (var t in motion.Tracks)
        {
            if (t.Usage != 0) continue;
            Quaternion? q = t.DataLength == 0 ? new Quaternion(t.Reference.X, t.Reference.Y, t.Reference.Z, t.Reference.W) : DecodeRotation(d, t);
            if (q is { } v && float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W) && v.LengthSquared() > 1e-6f)
                r[t.AnimId] = Quaternion.Normalize(v);
        }
        return r;
    }

    public static Quaternion? DecodeRotation(byte[] d, LmtTrack t)
    {
        int o = t.DataOffset;
        switch (t.BufferType)
        {
            case 4 when t.DataLength >= 12:
            {
                float x = F(d, o), y = F(d, o + 4), z = F(d, o + 8);
                return new Quaternion(x, y, z, MathF.Sqrt(MathF.Max(0, 1 - x * x - y * y - z * z)));
            }
            case 6 when t.DataLength >= 8:
            {
                ulong v = BinaryPrimitives.ReadUInt64LittleEndian(d.AsSpan(o));
                // Bit fields from the least significant bit: w, z, y, x (14 bits each), duration (8 bits).
                float C(int shift) { int n = (int)((v >> shift) & 0x3FFF); if (n > 8191) n -= 16384; return n / 4096f; }
                return new Quaternion(C(42), C(28), C(14), C(0));
            }
            case 7 when t.DataLength >= 4:
            {
                uint v = U32(d, o);
                float C(int shift) => ((int)((v >> shift) & 0x7F) - 8) * 0.0089285718f;
                return new Quaternion(C(21), C(14), C(7), C(0));
            }
            default:
                return null;
        }
    }

    private static ushort U16(byte[] d, int o) => BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(o));
    private static uint U32(byte[] d, int o) => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(o));
    private static float F(byte[] d, int o) => BinaryPrimitives.ReadSingleLittleEndian(d.AsSpan(o));
}
