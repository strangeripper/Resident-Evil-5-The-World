using System.IO.Compression;
using System.Text.RegularExpressions;

namespace RE5Editor.Core.Game;

/// <summary>
/// A downloaded mod as a .zip: finds the map archives (sNNN.arc) inside and unpacks the .arc files of their folder
/// (the map, its sNNNSub.arc and CoreResource.arc) into a folder of their own, so the editor can open the map. Nothing else
/// in the zip is unpacked or run, and nothing is written outside <c>destination</c>.
/// </summary>
public static class ModPackage
{
    private static readonly Regex MapName = new(@"^s\d{3}\.arc$", RegexOptions.IgnoreCase);

    /// <summary>Paths inside the zip of the map archives it holds.</summary>
    public static IReadOnlyList<string> MapsIn(string zipPath)
    {
        using var z = ZipFile.OpenRead(zipPath);
        return z.Entries.Where(e => MapName.IsMatch(e.Name)).Select(e => e.FullName).Order(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Unpacks the .arc files that sit in the same zip folder as <paramref name="mapEntry"/> into <paramref name="destination"/>
    /// (flat, by file name) and returns the unpacked map's path. Existing files of the same size are reused.
    /// </summary>
    public static string ExtractMap(string zipPath, string mapEntry, string destination)
    {
        using var z = ZipFile.OpenRead(zipPath);
        var map = z.GetEntry(mapEntry) ?? throw new FileNotFoundException($"{mapEntry} is not in the zip.");
        string folder = mapEntry[..^map.Name.Length];
        Directory.CreateDirectory(destination);
        string root = Path.GetFullPath(destination).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        foreach (var e in z.Entries.Where(e => e.FullName.Length == folder.Length + e.Name.Length && e.FullName.StartsWith(folder, StringComparison.Ordinal)
                                                && e.Name.EndsWith(".arc", StringComparison.OrdinalIgnoreCase)))
        {
            string target = Path.GetFullPath(Path.Combine(root, e.Name));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase) || e.Name.IndexOfAny(['/', '\\']) >= 0) continue; // never outside the folder
            if (File.Exists(target) && new FileInfo(target).Length == e.Length) continue;
            string tmp = target + ".part";
            e.ExtractToFile(tmp, overwrite: true);
            File.Move(tmp, target, overwrite: true);
        }
        return Path.Combine(root, map.Name);
    }

    // ---------------------------------------------------------------- mod packages (export and one-click install)

    /// <summary>The archive folder inside a package, laid out like the game folder (the usual layout of RE5 mods).</summary>
    public const string ArchiveFolder = "nativePC_MT/Image/Archive/";

    /// <summary>
    /// Writes a mod package: modinfo.ini (name, description, author, version, category: the fields RE5 mods commonly carry),
    /// readme.txt, an optional screenshot.jpg, and each archive under nativePC_MT/Image/Archive/. Written to a temporary
    /// file first, then moved into place.
    /// </summary>
    public static void Write(string zipPath, ModInfo info, IEnumerable<(string Name, string Path)> archives, byte[]? screenshotJpg, string readme)
    {
        string tmp = zipPath + ".part";
        File.Delete(tmp);
        using (var z = ZipFile.Open(tmp, ZipArchiveMode.Create))
        {
            void Text(string name, string text) { using var w = new StreamWriter(z.CreateEntry(name).Open()); w.Write(text.Replace("\r\n", "\n").Replace("\n", "\r\n")); }
            Text("modinfo.ini", info.ToIni());
            Text("readme.txt", readme);
            if (screenshotJpg is not null) using (var st = z.CreateEntry("screenshot.jpg", CompressionLevel.NoCompression).Open()) st.Write(screenshotJpg);
            foreach (var (name, path) in archives)
            {
                if (name.IndexOfAny(['/', '\\']) >= 0 || !name.EndsWith(".arc", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException($"Not an archive name: {name}");
                z.CreateEntryFromFile(path, ArchiveFolder + name, CompressionLevel.Optimal);
            }
        }
        File.Move(tmp, zipPath, overwrite: true);
    }

    /// <summary>modinfo.ini of a package, or a ModInfo named after the zip when it has none.</summary>
    public static ModInfo ReadInfo(string zipPath)
    {
        using var z = ZipFile.OpenRead(zipPath);
        var e = z.Entries.Where(x => x.Name.Equals("modinfo.ini", StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.FullName.Length).FirstOrDefault();
        if (e is null) return new ModInfo(Path.GetFileNameWithoutExtension(zipPath), "", "", "", "");
        using var r = new StreamReader(e.Open());
        return ModInfo.Parse(r.ReadToEnd());
    }

    /// <summary>The .arc files a package puts into the game's Archive folder: entries ending in nativePC_MT/Image/Archive/name.arc (any folder above it).</summary>
    public static IReadOnlyList<string> ArchivesIn(string zipPath)
    {
        using var z = ZipFile.OpenRead(zipPath);
        return z.Entries.Where(e => e.Name.EndsWith(".arc", StringComparison.OrdinalIgnoreCase)
                                    && e.FullName.Replace('\\', '/').EndsWith(ArchiveFolder + e.Name, StringComparison.OrdinalIgnoreCase))
                        .Select(e => e.FullName).ToList();
    }

    /// <summary>Unpacks a package's archives (see <see cref="ArchivesIn"/>) into <paramref name="destination"/>, flat by name; returns (name, path).</summary>
    public static List<(string Name, string Path)> ExtractArchives(string zipPath, string destination)
    {
        var names = ArchivesIn(zipPath);
        using var z = ZipFile.OpenRead(zipPath);
        Directory.CreateDirectory(destination);
        string root = Path.GetFullPath(destination).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        var result = new List<(string, string)>();
        foreach (var full in names)
        {
            var e = z.GetEntry(full)!;
            string target = Path.GetFullPath(Path.Combine(root, e.Name));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
            if (result.Any(r => r.Item1.Equals(e.Name, StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException($"The package holds {e.Name} twice.");
            e.ExtractToFile(target + ".part", overwrite: true);
            File.Move(target + ".part", target, overwrite: true);
            result.Add((e.Name, target));
        }
        return result;
    }
}

/// <summary>What modinfo.ini says about a mod.</summary>
public sealed record ModInfo(string Name, string Description, string Author, string Version, string Category)
{
    public string ToIni() =>
        $"name={One(Name)}\ndescription={One(Description)}\nauthor={One(Author)}\nversion={One(Version)}\ncategory={One(Category)}\n";
    private static string One(string s) => s.Replace("\r", " ").Replace("\n", " ").Trim();

    public static ModInfo Parse(string ini)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in ini.Split('\n'))
            if (line.IndexOf('=') is var i and > 0) d.TryAdd(line[..i].Trim(), line[(i + 1)..].Trim());
        string G(string k) => d.TryGetValue(k, out var v) ? v : "";
        return new ModInfo(G("name"), G("description"), G("author"), G("version"), G("category"));
    }
}
