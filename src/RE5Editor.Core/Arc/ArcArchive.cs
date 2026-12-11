using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace RE5Editor.Core.Arc;

public sealed class ArcFormatException(string message) : Exception(message);

/// <summary>One entry of an ARC v7 table (80 bytes on disk).</summary>
public sealed class ArcEntry
{
    public const int PathLength = 64;

    public required string Path { get; init; }
    public required uint TypeHash { get; init; }
    public required uint CompressedSize { get; init; }
    /// <summary>Decompressed size (low 29 bits of the packed field).</summary>
    public required uint DecompressedSize { get; init; }
    /// <summary>High 3 bits of the packed size field. RE5 PC uses 2 for every entry observed.</summary>
    public required uint Flags { get; init; }
    public required uint Offset { get; init; }
    public int Index { get; init; }

    public string TypeName => ResourceTypes.Describe(TypeHash);
    /// <summary>Stable key: path plus type hash (paths repeat across types, e.g. se_s400).</summary>
    public string Key => $"{Path}|{TypeHash:X8}";
}

/// <summary>
/// Reader for Capcom MT Framework ARC archives as shipped with Resident Evil 5 PC (version 7, zlib).
/// Layout (verified against s400.arc): "ARC\0", u16 version, u16 count, count * 80-byte entries,
/// zero padding to a 0x8000 boundary, then zlib payloads packed back to back.
/// </summary>
public sealed class ArcArchive
{
    public const int HeaderSize = 8;
    public const int EntrySize = 80;
    public const int DataAlignment = 0x8000;
    public const uint SizeMask = 0x1FFFFFFF;

    private readonly byte[] _data;

    public ushort Version { get; }
    public IReadOnlyList<ArcEntry> Entries { get; }
    public long FileLength => _data.Length;

    private ArcArchive(byte[] data, ushort version, List<ArcEntry> entries)
    {
        _data = data;
        Version = version;
        Entries = entries;
    }

    public static ArcArchive Open(string path) => Parse(File.ReadAllBytes(path));

    public static ArcArchive Parse(byte[] data)
    {
        if (data.Length < HeaderSize)
            throw new ArcFormatException("File is too small to be an ARC archive.");
        if (data[0] != (byte)'A' || data[1] != (byte)'R' || data[2] != (byte)'C' || data[3] != 0)
            throw new ArcFormatException("Missing ARC\\0 signature.");
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(4));
        if (version != 7)
            throw new ArcFormatException($"Unsupported ARC version {version}; only version 7 (RE5 PC) is supported.");
        int count = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6));
        long tableEnd = HeaderSize + (long)count * EntrySize;
        if (tableEnd > data.Length)
            throw new ArcFormatException($"Entry table ({count} entries) extends beyond end of file.");

        var entries = new List<ArcEntry>(count);
        for (int i = 0; i < count; i++)
        {
            var e = data.AsSpan(HeaderSize + i * EntrySize, EntrySize);
            int nul = e[..ArcEntry.PathLength].IndexOf((byte)0);
            if (nul < 0)
                throw new ArcFormatException($"Entry {i}: path is not NUL-terminated.");
            string path = Encoding.ASCII.GetString(e[..nul]);
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(e[64..]);
            uint csize = BinaryPrimitives.ReadUInt32LittleEndian(e[68..]);
            uint packed = BinaryPrimitives.ReadUInt32LittleEndian(e[72..]);
            uint offset = BinaryPrimitives.ReadUInt32LittleEndian(e[76..]);
            if (offset < tableEnd || (long)offset + csize > data.Length)
                throw new ArcFormatException($"Entry {i} ({path}): payload range 0x{offset:X}+{csize} is outside the data area.");
            entries.Add(new ArcEntry
            {
                Index = i, Path = path, TypeHash = type, CompressedSize = csize,
                DecompressedSize = packed & SizeMask, Flags = packed >> 29, Offset = offset,
            });
        }
        return new ArcArchive(data, version, entries);
    }

    public ReadOnlyMemory<byte> GetCompressed(ArcEntry entry) =>
        _data.AsMemory((int)entry.Offset, (int)entry.CompressedSize);

    public byte[] Extract(ArcEntry entry)
    {
        var result = ArcCompression.Decompress(GetCompressed(entry).Span, (int)entry.DecompressedSize);
        return result;
    }

    public ArcEntry? Find(string path, uint typeHash) =>
        Entries.FirstOrDefault(e => e.TypeHash == typeHash && string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<ArcEntry> FindByPrefix(string prefix) =>
        Entries.Where(e => e.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}

public static class ArcCompression
{
    public static byte[] Decompress(ReadOnlySpan<byte> compressed, int expectedSize)
    {
        var output = new byte[expectedSize];
        using var ms = new MemoryStream(compressed.ToArray(), writable: false);
        using var z = new ZLibStream(ms, CompressionMode.Decompress);
        int read = 0;
        while (read < expectedSize)
        {
            int n = z.Read(output, read, expectedSize - read);
            if (n == 0) break;
            read += n;
        }
        if (read != expectedSize)
            throw new ArcFormatException($"Decompressed {read} bytes, expected {expectedSize}.");
        if (z.ReadByte() != -1)
            throw new ArcFormatException($"Compressed stream holds more than the declared {expectedSize} bytes.");
        return output;
    }

    public static byte[] Compress(ReadOnlySpan<byte> data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            z.Write(data);
        return ms.ToArray();
    }
}
