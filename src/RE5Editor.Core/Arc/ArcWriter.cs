using System.Buffers.Binary;
using System.Text;

namespace RE5Editor.Core.Arc;

/// <summary>An entry to be written. Supply either <see cref="Compressed"/> (preserved payload) or <see cref="Data"/>.</summary>
public sealed class ArcWriteEntry
{
    public required string Path { get; init; }
    public required uint TypeHash { get; init; }
    public uint Flags { get; init; } = 2;
    public ReadOnlyMemory<byte>? Compressed { get; init; }
    public int DecompressedSize { get; init; }
    public ReadOnlyMemory<byte>? Data { get; init; }

    public static ArcWriteEntry Preserve(ArcArchive source, ArcEntry e) => new()
    {
        Path = e.Path, TypeHash = e.TypeHash, Flags = e.Flags,
        Compressed = source.GetCompressed(e), DecompressedSize = (int)e.DecompressedSize,
    };

    public static ArcWriteEntry Replace(ArcEntry e, byte[] data) => new()
    {
        Path = e.Path, TypeHash = e.TypeHash, Flags = e.Flags, Data = data,
    };
}

/// <summary>Writes ARC v7 archives in the same layout as the retail files.</summary>
public static class ArcWriter
{
    public static byte[] Build(IReadOnlyList<ArcWriteEntry> entries)
    {
        if (entries.Count > ushort.MaxValue)
            throw new ArcFormatException("Too many entries for an ARC archive.");

        var payloads = new List<(byte[] Bytes, int Size)>(entries.Count);
        foreach (var e in entries)
        {
            if (e.Compressed is { } c)
            {
                payloads.Add((c.ToArray(), e.DecompressedSize));
            }
            else if (e.Data is { } d)
            {
                payloads.Add((ArcCompression.Compress(d.Span), d.Length));
            }
            else throw new ArcFormatException($"{e.Path}: no payload supplied.");
            if ((uint)payloads[^1].Size > ArcArchive.SizeMask)
                throw new ArcFormatException($"{e.Path}: decompressed size exceeds 29-bit limit.");
            if (e.Flags > 7) throw new ArcFormatException($"{e.Path}: flags must fit in 3 bits.");
        }

        long tableEnd = ArcArchive.HeaderSize + (long)entries.Count * ArcArchive.EntrySize;
        long dataStart = (tableEnd + ArcArchive.DataAlignment - 1) / ArcArchive.DataAlignment * ArcArchive.DataAlignment;
        long total = dataStart + payloads.Sum(p => (long)p.Bytes.Length);
        if (total > int.MaxValue) throw new ArcFormatException("Archive too large.");

        var buf = new byte[total];
        "ARC\0"u8.CopyTo(buf);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(4), 7);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(6), (ushort)entries.Count);

        long offset = dataStart;
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            var slot = buf.AsSpan(ArcArchive.HeaderSize + i * ArcArchive.EntrySize, ArcArchive.EntrySize);
            byte[] pathBytes = Encoding.ASCII.GetBytes(e.Path);
            if (pathBytes.Length >= ArcEntry.PathLength)
                throw new ArcFormatException($"Path too long for ARC entry: {e.Path}");
            if (pathBytes.Any(b => b >= 0x80) || e.Path.Contains('/') || e.Path.Contains(".."))
                throw new ArcFormatException($"Invalid ARC entry path: {e.Path}");
            pathBytes.CopyTo(slot);
            var (bytes, size) = payloads[i];
            BinaryPrimitives.WriteUInt32LittleEndian(slot[64..], e.TypeHash);
            BinaryPrimitives.WriteUInt32LittleEndian(slot[68..], (uint)bytes.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(slot[72..], ((uint)size & ArcArchive.SizeMask) | (e.Flags << 29));
            BinaryPrimitives.WriteUInt32LittleEndian(slot[76..], (uint)offset);
            bytes.CopyTo(buf.AsSpan((int)offset));
            offset += bytes.Length;
        }
        return buf;
    }

    /// <summary>Writes atomically: temp file in the same directory, flushed, then moved over the target.</summary>
    public static void WriteAtomic(string path, byte[] content)
    {
        string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!;
        Directory.CreateDirectory(dir);
        string tmp = System.IO.Path.Combine(dir, $".{System.IO.Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                fs.Write(content);
                fs.Flush(flushToDisk: true);
            }
            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }
}
