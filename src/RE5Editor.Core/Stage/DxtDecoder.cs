namespace RE5Editor.Core.Stage;

/// <summary>CPU decoder for DXT1/DXT3/DXT5 (S3TC, the public block-compression scheme) into 32-bit BGRA, for previews.</summary>
public static class DxtDecoder
{
    /// <summary>Decodes the first mip of <paramref name="tex"/> into BGRA bytes (width × height × 4).</summary>
    public static byte[] DecodeBgra(TexFile tex)
    {
        if (tex.Format == TexFormat.Unknown || tex.Mips.Count == 0) throw new NotSupportedException($"Texture format {tex.FourCC} is not supported for previews.");
        int w = tex.Width, h = tex.Height, bb = TexFile.BlockBytes(tex.Format);
        var src = tex.Mips[0].Span;
        var dst = new byte[w * h * 4];
        Span<uint> col = stackalloc uint[4];
        Span<byte> alpha = stackalloc byte[16];
        Span<byte> pal = stackalloc byte[8]; // outside the loop: stackalloc in a loop grows the stack per block (overflowed on large DXT5 menu textures)
        int bw = (w + 3) / 4, bh = (h + 3) / 4;
        for (int by = 0; by < bh; by++)
            for (int bx = 0; bx < bw; bx++)
            {
                var blk = src.Slice((by * bw + bx) * bb, bb);
                var colorBlock = tex.Format == TexFormat.Dxt1 ? blk : blk[8..];
                alpha.Fill(255);
                if (tex.Format == TexFormat.Dxt3)
                    for (int i = 0; i < 16; i++) alpha[i] = (byte)(((blk[i / 2] >> (i % 2 * 4)) & 0xF) * 17);
                else if (tex.Format == TexFormat.Dxt5)
                {
                    byte a0 = blk[0], a1 = blk[1];
                    pal[0] = a0; pal[1] = a1;
                    if (a0 > a1) for (int i = 1; i < 7; i++) pal[i + 1] = (byte)(((7 - i) * a0 + i * a1) / 7);
                    else { for (int i = 1; i < 5; i++) pal[i + 1] = (byte)(((5 - i) * a0 + i * a1) / 5); pal[6] = 0; pal[7] = 255; }
                    ulong bits = 0;
                    for (int i = 0; i < 6; i++) bits |= (ulong)blk[2 + i] << (8 * i);
                    for (int i = 0; i < 16; i++) alpha[i] = pal[(int)((bits >> (3 * i)) & 7)];
                }
                ushort c0 = (ushort)(colorBlock[0] | colorBlock[1] << 8), c1 = (ushort)(colorBlock[2] | colorBlock[3] << 8);
                col[0] = Rgb565(c0); col[1] = Rgb565(c1);
                if (c0 > c1 || tex.Format != TexFormat.Dxt1) { col[2] = Mix(col[0], col[1], 2, 1, 3); col[3] = Mix(col[0], col[1], 1, 2, 3); }
                else { col[2] = Mix(col[0], col[1], 1, 1, 2); col[3] = 0; }
                uint idx = (uint)(colorBlock[4] | colorBlock[5] << 8 | colorBlock[6] << 16 | colorBlock[7] << 24);
                for (int i = 0; i < 16; i++)
                {
                    int x = bx * 4 + i % 4, y = by * 4 + i / 4;
                    if (x >= w || y >= h) continue;
                    int k = (int)((idx >> (2 * i)) & 3);
                    uint c = col[k];
                    int o = (y * w + x) * 4;
                    dst[o] = (byte)c; dst[o + 1] = (byte)(c >> 8); dst[o + 2] = (byte)(c >> 16);
                    dst[o + 3] = tex.Format == TexFormat.Dxt1 ? (byte)(c0 <= c1 && k == 3 ? 0 : 255) : alpha[i];
                }
            }
        return dst;
    }

    private static uint Rgb565(ushort c)
    {
        uint r = (uint)((c >> 11) & 31), g = (uint)((c >> 5) & 63), b = (uint)(c & 31);
        r = r << 3 | r >> 2; g = g << 2 | g >> 4; b = b << 3 | b >> 2;
        return b | g << 8 | r << 16;
    }

    private static uint Mix(uint a, uint b, int wa, int wb, int d)
    {
        uint Ch(int s) => (uint)((((a >> s) & 255) * wa + ((b >> s) & 255) * wb) / d);
        return Ch(0) | Ch(8) << 8 | Ch(16) << 16;
    }
}
