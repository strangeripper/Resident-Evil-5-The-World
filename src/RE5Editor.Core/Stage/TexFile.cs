using System.Buffers.Binary;

namespace RE5Editor.Core.Stage;

public enum TexFormat { Unknown, Dxt1, Dxt3, Dxt5 }

/// <summary>
/// RE5 PC texture (rTexture, "TEX\0" version 0x70). Layout verified locally on s400 textures:
/// u16 version @4, u8 mip count @8, u8 image count @9 (6 = cube map), u16 width @12, u16 height @14,
/// FourCC @20 (DXT1/DXT3/DXT5), header 0x28 bytes, then mipCount × imageCount u32 data offsets.
/// File sizes match header + offset table + the full DXT mip chain exactly (e.g. 1024×512 DXT5, 11 mips = 699,172 B).
/// </summary>
public sealed class TexFile
{
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required TexFormat Format { get; init; }
    public required string FourCC { get; init; }
    public required int ImageCount { get; init; }
    /// <summary>
    /// Three floats at 0x18. 1.0 on almost every base/normal/mask map; lightmaps carry other equal values
    /// (e.g. 0.784 on s400 jimen LM, 4.0 on the DXT5 *_LM_HQ maps). Treated as an RGB intensity scale for display;
    /// meaning inferred from the value pattern, not confirmed in the game's shaders.
    /// </summary>
    public System.Numerics.Vector3 ColorScale { get; init; } = System.Numerics.Vector3.One;
    /// <summary>Mip levels of the first image, largest first, as raw block-compressed data.</summary>
    public required IReadOnlyList<ReadOnlyMemory<byte>> Mips { get; init; }

    public bool HasAlpha => Format is TexFormat.Dxt3 or TexFormat.Dxt5;

    /// <summary>
    /// DXT1 "punch-through" transparency: a block with colour0 &lt;= colour1 that uses index 3 is see-through (S3TC spec).
    /// Leaves, fences and grass cards use it; without an alpha test they draw as black squares. Checks the top mip.
    /// </summary>
    public bool HasPunchThrough
    {
        get
        {
            if (Format != TexFormat.Dxt1 || Mips.Count == 0) return false;
            var d = Mips[0].Span;
            for (int o = 0; o + 8 <= d.Length; o += 8)
            {
                int c0 = d[o] | d[o + 1] << 8, c1 = d[o + 2] | d[o + 3] << 8;
                if (c0 > c1) continue;
                uint bits = (uint)(d[o + 4] | d[o + 5] << 8 | d[o + 6] << 16 | d[o + 7] << 24);
                for (int i = 0; i < 16; i++) if (((bits >> (2 * i)) & 3) == 3) return true;
            }
            return false;
        }
    }

    public static int BlockBytes(TexFormat f) => f == TexFormat.Dxt1 ? 8 : 16;

    public static int MipSize(TexFormat f, int w, int h) => Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * BlockBytes(f);

    public static TexFile Parse(byte[] d)
    {
        if (d.Length < 0x28 || !d.AsSpan(0, 4).SequenceEqual("TEX\0"u8)) throw new InvalidDataException("Not a TEX file.");
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(4));
        if (version != 0x70) throw new InvalidDataException($"TEX version 0x{version:X} is not supported.");
        int mips = d[8], images = d[9];
        int w = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(12)), h = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(14));
        string cc = System.Text.Encoding.ASCII.GetString(d, 20, 4);
        var fmt = cc switch { "DXT1" => TexFormat.Dxt1, "DXT3" => TexFormat.Dxt3, "DXT5" => TexFormat.Dxt5, _ => TexFormat.Unknown };
        if (mips == 0 || images == 0 || w == 0 || h == 0) throw new InvalidDataException("Empty texture.");
        if (0x28 + mips * images * 4 > d.Length) throw new InvalidDataException("Texture offset table is truncated.");
        var list = new List<ReadOnlyMemory<byte>>();
        // Cube maps (6 images, header kind 0x13) carry extra data before the offsets; not needed for stage rendering.
        if (fmt != TexFormat.Unknown && images == 1)
        {
            int mw = w, mh = h;
            for (int m = 0; m < mips; m++)
            {
                int off = (int)BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(0x28 + m * 4));
                int size = MipSize(fmt, mw, mh);
                if (off < 0 || (long)off + size > d.Length) throw new InvalidDataException($"Mip {m} extends beyond end of file.");
                list.Add(d.AsMemory(off, size));
                mw = Math.Max(1, mw / 2); mh = Math.Max(1, mh / 2);
            }
        }
        var scale = new System.Numerics.Vector3(BitConverter.ToSingle(d, 0x18), BitConverter.ToSingle(d, 0x1C), BitConverter.ToSingle(d, 0x20));
        if (!float.IsFinite(scale.X + scale.Y + scale.Z) || scale.X <= 0) scale = System.Numerics.Vector3.One;
        return new TexFile { Width = w, Height = h, Format = fmt, FourCC = cc, ImageCount = images, Mips = list, ColorScale = scale };
    }
}
