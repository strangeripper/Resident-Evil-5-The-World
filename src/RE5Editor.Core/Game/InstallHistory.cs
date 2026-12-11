namespace RE5Editor.Core.Game;

/// <summary>
/// Remembers, in the backup folder, which game file contents are the game's own ("originals") and which the editor put
/// there ("installed"), so Restore Original always goes back to the files from before the editor first replaced them,
/// even after several installs on top of each other. Files: originals.txt and installed.txt, one "name|sha256" per line.
/// </summary>
public sealed class InstallHistory
{
    private readonly string _folder;
    private readonly Dictionary<string, string> _originals = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _installed = new(StringComparer.OrdinalIgnoreCase);

    public InstallHistory(string backupFolder)
    {
        _folder = backupFolder;
        foreach (var (n, s) in Read("originals.txt")) _originals.TryAdd(n, s);
        foreach (var (n, s) in Read("installed.txt")) _installed.Add(Key(n, s));
    }

    private static string Key(string name, string sha) => name + "|" + sha;
    private IEnumerable<(string Name, string Sha)> Read(string file)
    {
        string p = Path.Combine(_folder, file);
        if (!File.Exists(p)) yield break;
        foreach (var l in File.ReadAllLines(p))
            if (l.Split('|') is [var n, var s] && n.Length > 0 && s.Length == 64) yield return (n, s.ToUpperInvariant());
    }

    public IReadOnlyDictionary<string, string> Originals => _originals;
    public bool WasInstalled(string name, string sha) => _installed.Contains(Key(name, sha.ToUpperInvariant()));

    /// <summary>The backup file name for a game file with this content: "{name without .arc}.{first 16 of sha}.arc".</summary>
    public static string BackupName(string name, string sha) => $"{Path.GetFileNameWithoutExtension(name)}.{sha[..16].ToUpperInvariant()}.arc";

    /// <summary>
    /// Called before a game file is replaced, with the content it has now. The first content seen for a name that the
    /// editor did not put there itself becomes that name's original.
    /// </summary>
    public void NoteReplacing(string name, string currentSha)
    {
        currentSha = currentSha.ToUpperInvariant();
        if (_originals.ContainsKey(name) || WasInstalled(name, currentSha)) return;
        _originals[name] = currentSha;
        Directory.CreateDirectory(_folder);
        File.AppendAllLines(Path.Combine(_folder, "originals.txt"), [Key(name, currentSha)]);
    }

    /// <summary>Called after the editor put a file with this content into the game.</summary>
    public void NoteInstalled(string name, string sha)
    {
        sha = sha.ToUpperInvariant();
        if (!_installed.Add(Key(name, sha))) return;
        Directory.CreateDirectory(_folder);
        File.AppendAllLines(Path.Combine(_folder, "installed.txt"), [Key(name, sha)]);
    }

    /// <summary>The backup holding a name's original, if it is in the folder.</summary>
    public string? OriginalBackup(string name) =>
        _originals.TryGetValue(name, out var sha) && Path.Combine(_folder, BackupName(name, sha)) is var p && File.Exists(p) ? p : null;
}
