namespace RE5Editor.Core.Game;

/// <summary>Locates and describes a Resident Evil 5 PC installation. Never writes to it.</summary>
public sealed class GameInstall
{
    public string Root { get; }
    public string NativeDir => Path.Combine(Root, "nativePC_MT");
    public string ArchiveDir => Path.Combine(NativeDir, "Image", "Archive");
    public string? Executable { get; }
    public long ExecutableSize { get; }

    private GameInstall(string root, string? exe)
    {
        Root = root;
        Executable = exe;
        ExecutableSize = exe is null ? 0 : new FileInfo(exe).Length;
    }

    public static readonly string DefaultSteamPath =
        @"C:\Program Files (x86)\Steam\steamapps\common\Resident Evil 5";

    public static bool TryOpen(string root, out GameInstall? install, out string error)
    {
        install = null;
        error = "";
        if (!Directory.Exists(root)) { error = "Folder does not exist."; return false; }
        // Accept the game root or nativePC_MT itself.
        if (Path.GetFileName(root.TrimEnd('\\', '/')).Equals("nativePC_MT", StringComparison.OrdinalIgnoreCase))
            root = Path.GetDirectoryName(root.TrimEnd('\\', '/'))!;
        string archive = Path.Combine(root, "nativePC_MT", "Image", "Archive");
        if (!Directory.Exists(archive)) { error = "nativePC_MT\\Image\\Archive not found. Select the Resident Evil 5 folder."; return false; }
        string? exe = new[] { "re5dx9.exe", "RE5DX10.EXE", "re5dx10.exe" }
            .Select(n => Path.Combine(root, n)).FirstOrDefault(File.Exists);
        install = new GameInstall(root, exe);
        return true;
    }

    /// <summary>Edition label. Gold Edition ships re5dx9.exe only (verified on this installation).</summary>
    public string Describe() =>
        Executable is null ? "Unknown executable" : $"{Path.GetFileName(Executable)} ({ExecutableSize:N0} bytes)";

    public string StageArchive(string stageId) => Path.Combine(ArchiveDir, stageId + ".arc");

    /// <summary>True if <paramref name="path"/> lies inside this installation.</summary>
    public bool Contains(string path)
    {
        string full = Path.GetFullPath(path);
        string root = Path.GetFullPath(Root).TrimEnd('\\') + "\\";
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed record StageInfo(string Id, string Name, string Mode);

/// <summary>Stage identifiers. Mercenaries names are community-documented (FluffyQuack stages.txt) and match archive names on disk.</summary>
public static class StageCatalog
{
    public static readonly IReadOnlyList<StageInfo> Mercenaries =
    [
        new("s400", "Public Assembly", "Mercenaries"),
        new("s401", "The Mines", "Mercenaries"),
        new("s402", "The Village", "Mercenaries"),
        new("s403", "Ancient Ruins", "Mercenaries"),
        new("s404", "Experimental Facility", "Mercenaries"),
        new("s405", "Missile Area", "Mercenaries"),
        new("s406", "Ship Deck", "Mercenaries"),
        new("s407", "Prison", "Mercenaries"),
    ];
}
