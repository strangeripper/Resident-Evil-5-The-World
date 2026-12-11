using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace RE5Editor.Core.Analysis;

/// <summary>Read-only helpers for the binary inspector: 16-byte hex rows, value interpretation and byte search.</summary>
public static class HexDump
{
    public const int RowBytes = 16;

    public static int RowCount(int length) => (length + RowBytes - 1) / RowBytes;

    /// <summary>Hex and ASCII text of one 16-byte row.</summary>
    public static (string Offset, string Hex, string Ascii) Row(ReadOnlySpan<byte> data, int row)
    {
        int start = row * RowBytes, n = Math.Clamp(data.Length - start, 0, RowBytes);
        var hex = new StringBuilder(RowBytes * 3 + 1);
        var asc = new StringBuilder(RowBytes);
        for (int i = 0; i < RowBytes; i++)
        {
            if (i == 8) hex.Append(' ');
            if (i < n) { byte b = data[start + i]; hex.Append(b.ToString("X2", CultureInfo.InvariantCulture)).Append(' '); asc.Append(b is >= 0x20 and < 0x7F ? (char)b : '.'); }
            else hex.Append("   ");
        }
        return (start.ToString("X8", CultureInfo.InvariantCulture), hex.ToString().TrimEnd(), asc.ToString());
    }

    /// <summary>The value at <paramref name="offset"/> read as each common little-endian type (only those that fit).</summary>
    public static IReadOnlyList<(string Type, string Value)> Interpret(ReadOnlySpan<byte> d, int offset)
    {
        var r = new List<(string, string)>();
        if (offset < 0 || offset >= d.Length) return r;
        var s = d[offset..];
        var ic = CultureInfo.InvariantCulture;
        r.Add(("u8 / s8", $"{s[0]} / {(sbyte)s[0]}"));
        if (s.Length >= 2) r.Add(("u16 / s16", $"{BinaryPrimitives.ReadUInt16LittleEndian(s)} / {BinaryPrimitives.ReadInt16LittleEndian(s)}"));
        if (s.Length >= 4)
        {
            uint u = BinaryPrimitives.ReadUInt32LittleEndian(s);
            r.Add(("u32 / s32", $"{u} / {(int)u}"));
            r.Add(("u32 hex", "0x" + u.ToString("X8", ic)));
            r.Add(("f32", BinaryPrimitives.ReadSingleLittleEndian(s).ToString("R", ic)));
        }
        if (s.Length >= 8) r.Add(("f64", BinaryPrimitives.ReadDoubleLittleEndian(s).ToString("R", ic)));
        if (s.Length >= 12)
            r.Add(("vec3 f32", $"{BinaryPrimitives.ReadSingleLittleEndian(s).ToString("0.###", ic)}, {BinaryPrimitives.ReadSingleLittleEndian(s[4..]).ToString("0.###", ic)}, {BinaryPrimitives.ReadSingleLittleEndian(s[8..]).ToString("0.###", ic)}"));
        int len = 0;
        while (len < s.Length && len < 64 && s[len] is >= 0x20 and < 0x7F) len++;
        if (len > 0) r.Add(("ASCII", Encoding.ASCII.GetString(s[..len])));
        return r;
    }

    /// <summary>
    /// Parses a search pattern: "hex: 4C 4D 54", plain hex pairs ("4C4D54"), or text in quotes ("\"LMT\"").
    /// Returns null when it is neither.
    /// </summary>
    public static byte[]? ParsePattern(string text)
    {
        text = text.Trim();
        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"') return Encoding.ASCII.GetBytes(text[1..^1]);
        string h = text.StartsWith("hex:", StringComparison.OrdinalIgnoreCase) ? text[4..] : text;
        h = new string(h.Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (h.Length == 0 || h.Length % 2 != 0 || !h.All(Uri.IsHexDigit)) return null;
        return Convert.FromHexString(h);
    }

    /// <summary>Next occurrence of <paramref name="pattern"/> at or after <paramref name="from"/>, wrapping around; -1 if none.</summary>
    public static int Find(ReadOnlySpan<byte> data, ReadOnlySpan<byte> pattern, int from)
    {
        if (pattern.IsEmpty) return -1;
        from = Math.Clamp(from, 0, data.Length);
        int i = data[from..].IndexOf(pattern);
        if (i >= 0) return from + i;
        i = data.IndexOf(pattern);
        return i;
    }
}
