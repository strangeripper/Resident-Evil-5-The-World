using System.IO.Compression;
using RE5Editor.Core.Game;

namespace RE5Editor.Tests;

public class ModPackageTests
{
    [Fact]
    public void FindsMapAndUnpacksOnlyArcFilesOfItsFolder()
    {
        string dir = Path.Combine(Path.GetTempPath(), "re5axis_modpkg_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string zip = Path.Combine(dir, "mod.zip");
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                void Add(string name, string text) { using var w = new StreamWriter(z.CreateEntry(name).Open()); w.Write(text); }
                Add("nativePC_MT/Image/Archive/s403.arc", "map");
                Add("nativePC_MT/Image/Archive/s403Sub.arc", "sub");
                Add("nativePC_MT/Image/Archive/CoreResource.arc", "core");
                Add("nativePC_MT/Image/Archive/readme.txt", "no");
                Add("nativePC_MT/sound/x.arc", "other folder");
                Add("modinfo.ini", "x");
            }
            Assert.Equal(["nativePC_MT/Image/Archive/s403.arc"], ModPackage.MapsIn(zip));
            string dest = Path.Combine(dir, "out");
            string map = ModPackage.ExtractMap(zip, "nativePC_MT/Image/Archive/s403.arc", dest);
            Assert.Equal("map", File.ReadAllText(map));
            Assert.Equal(["CoreResource.arc", "s403.arc", "s403Sub.arc"], Directory.GetFiles(dest).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray()!);
        }
        finally { Directory.Delete(dir, true); }
    }
}

public class ModPackageWriteTests
{
    [Fact]
    public void PackageRoundTrip()
    {
        string dir = Path.Combine(Path.GetTempPath(), "re5axis_pkgw_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string arc = Path.Combine(dir, "built.arc");
            File.WriteAllBytes(arc, [1, 2, 3]);
            string zip = Path.Combine(dir, "my mod.zip");
            var info = new ModInfo("My map", "Line one\nline two", "Me", "1.2", "Stages");
            ModPackage.Write(zip, info, [("s400.arc", arc)], [0xFF, 0xD8], "readme");
            Assert.Equal(info with { Description = "Line one line two" }, ModPackage.ReadInfo(zip));
            Assert.Equal(["nativePC_MT/Image/Archive/s400.arc"], ModPackage.ArchivesIn(zip));
            var got = ModPackage.ExtractArchives(zip, Path.Combine(dir, "x"));
            Assert.Equal("s400.arc", got.Single().Name);
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(got.Single().Path));
            Assert.Throws<ArgumentException>(() => ModPackage.Write(zip, info, [("../evil.arc", arc)], null, ""));
        }
        finally { Directory.Delete(dir, true); }
    }
}
