using RE5Editor.Core.Game;

namespace RE5Editor.Tests;

public class InstallHistoryTests
{
    private static string Sha(char c) => new(c, 64);

    [Fact]
    public void OriginalIsTheFirstContentTheEditorDidNotInstall()
    {
        string dir = Path.Combine(Path.GetTempPath(), "re5axis_hist_" + Guid.NewGuid().ToString("N"));
        try
        {
            var h = new InstallHistory(dir);
            h.NoteReplacing("s403.arc", Sha('A'));   // game's own file
            h.NoteInstalled("s403.arc", Sha('B'));   // first build
            h.NoteReplacing("s403.arc", Sha('B'));   // second install on top: B is ours, not an original
            h.NoteInstalled("s403.arc", Sha('C'));
            var again = new InstallHistory(dir);     // read back from disk
            Assert.Equal(Sha('A'), again.Originals["s403.arc"]);
            Assert.True(again.WasInstalled("s403.arc", Sha('c')));
            File.WriteAllText(Path.Combine(dir, InstallHistory.BackupName("s403.arc", Sha('A'))), "x");
            Assert.NotNull(again.OriginalBackup("s403.arc"));
            Assert.Null(again.OriginalBackup("s400.arc"));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
