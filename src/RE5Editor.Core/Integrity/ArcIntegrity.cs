using System.Security.Cryptography;
using System.Text;
using RE5Editor.Core.Arc;

namespace RE5Editor.Core.Integrity;

public enum EntryComparison { Identical, PayloadIdenticalRecompressed, Modified, Missing, Added }

public sealed record EntryDiff(string Key, EntryComparison Result, string Detail);

public sealed class ArcIntegrityReport
{
    public required string OriginalSha256 { get; init; }
    public required string RebuiltSha256 { get; init; }
    public required int OriginalCount { get; init; }
    public required int RebuiltCount { get; init; }
    public required bool OrderPreserved { get; init; }
    public required List<EntryDiff> Entries { get; init; }

    public int Count(EntryComparison c) => Entries.Count(e => e.Result == c);

    /// <summary>True when no entry differs other than those in <paramref name="expectedModified"/>.</summary>
    /// <summary>Entries named in <paramref name="expectedModified"/> may also be new ones (added after every original entry).</summary>
    public bool OnlyExpectedChanges(IReadOnlySet<string> expectedModified) =>
        OrderPreserved &&
        Entries.All(e => e.Result is EntryComparison.Identical or EntryComparison.PayloadIdenticalRecompressed
                         || (e.Result is EntryComparison.Modified or EntryComparison.Added && expectedModified.Contains(e.Key)))
        && expectedModified.All(k => Entries.Any(e => e.Key == k && e.Result is EntryComparison.Modified or EntryComparison.Added));

    public string ToText()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Original SHA-256: {OriginalSha256}");
        sb.AppendLine($"Rebuilt  SHA-256: {RebuiltSha256}");
        sb.AppendLine($"Entries: original {OriginalCount}, rebuilt {RebuiltCount}, order preserved: {OrderPreserved}");
        foreach (EntryComparison c in Enum.GetValues<EntryComparison>())
            sb.AppendLine($"  {c}: {Count(c)}");
        foreach (var e in Entries.Where(e => e.Result is not (EntryComparison.Identical or EntryComparison.PayloadIdenticalRecompressed)))
            sb.AppendLine($"  [{e.Result}] {e.Key} {e.Detail}");
        return sb.ToString();
    }
}

public static class ArcIntegrity
{
    public static string Sha256Hex(ReadOnlySpan<byte> data) => Convert.ToHexString(SHA256.HashData(data));

    public static string Sha256File(string path)
    {
        using var fs = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(fs));
    }

    /// <summary>Decodes every entry of both archives and compares payloads by key (path + type).</summary>
    public static ArcIntegrityReport Compare(byte[] originalBytes, byte[] rebuiltBytes)
    {
        var a = ArcArchive.Parse(originalBytes);
        var b = ArcArchive.Parse(rebuiltBytes);
        var bByKey = new Dictionary<string, ArcEntry>();
        foreach (var e in b.Entries)
            if (!bByKey.TryAdd(e.Key, e))
                throw new ArcFormatException($"Duplicate entry key in rebuilt archive: {e.Key}");

        var diffs = new List<EntryDiff>();
        foreach (var ea in a.Entries)
        {
            if (!bByKey.Remove(ea.Key, out var eb))
            {
                diffs.Add(new(ea.Key, EntryComparison.Missing, ""));
                continue;
            }
            bool sameCompressed = a.GetCompressed(ea).Span.SequenceEqual(b.GetCompressed(eb).Span);
            byte[] da = a.Extract(ea), db = b.Extract(eb);
            if (!da.AsSpan().SequenceEqual(db))
            {
                diffs.Add(new(ea.Key, EntryComparison.Modified, Describe(da, db)));
            }
            else if (ea.Flags != eb.Flags)
            {
                diffs.Add(new(ea.Key, EntryComparison.Modified, $"flags {ea.Flags} -> {eb.Flags}"));
            }
            else
            {
                diffs.Add(new(ea.Key, sameCompressed ? EntryComparison.Identical : EntryComparison.PayloadIdenticalRecompressed, ""));
            }
        }
        foreach (var k in bByKey.Keys) diffs.Add(new(k, EntryComparison.Added, ""));

        // Order: the original entries come first, in their order; added entries may only follow them.
        bool order = a.Entries.Count <= b.Entries.Count &&
                     a.Entries.Select(e => e.Key).SequenceEqual(b.Entries.Take(a.Entries.Count).Select(e => e.Key));
        return new ArcIntegrityReport
        {
            OriginalSha256 = Sha256Hex(originalBytes), RebuiltSha256 = Sha256Hex(rebuiltBytes),
            OriginalCount = a.Entries.Count, RebuiltCount = b.Entries.Count,
            OrderPreserved = order, Entries = diffs,
        };
    }

    private static string Describe(byte[] a, byte[] b)
    {
        int n = Math.Min(a.Length, b.Length), changed = 0, first = -1;
        for (int i = 0; i < n; i++)
            if (a[i] != b[i]) { changed++; if (first < 0) first = i; }
        return $"size {a.Length} -> {b.Length}, {changed} differing bytes in common range" +
               (first >= 0 ? $", first at 0x{first:X}" : "");
    }
}

public static class SafePaths
{
    /// <summary>Resolves an archive-internal path under <paramref name="root"/>, rejecting escapes.</summary>
    public static string Resolve(string root, string archivePath)
    {
        string fullRoot = Path.GetFullPath(root);
        if (!fullRoot.EndsWith(Path.DirectorySeparatorChar)) fullRoot += Path.DirectorySeparatorChar;
        string rel = archivePath.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(rel) || rel.Split(Path.DirectorySeparatorChar).Any(p => p is ".." or "."))
            throw new InvalidOperationException($"Unsafe archive path: {archivePath}");
        string full = Path.GetFullPath(Path.Combine(fullRoot, rel));
        if (!full.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Archive path escapes workspace: {archivePath}");
        return full;
    }
}
