namespace RE5Editor.App;

/// <summary>
/// A plain-text report to paste when asking for help: version, Windows, graphics, what was open and the last messages.
/// Private folders are replaced (user folder → %USERPROFILE%, game folder → &lt;game&gt;).
/// </summary>
internal static class ProblemReport
{
    private static readonly Queue<string> Recent = new();
    public static string? GameRoot { get; set; }
    public static string? GraphicsInfo { get; set; }
    public static string? OpenMap { get; set; }

    public static void Note(string line)
    {
        lock (Recent) { Recent.Enqueue(line); while (Recent.Count > 80) Recent.Dequeue(); }
    }

    public static string Build(string? problem, Exception? ex = null)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Resident Evil 5 The World problem report");
        sb.AppendLine($"Version: {typeof(ProblemReport).Assembly.GetName().Version}");
        sb.AppendLine($"Windows: {Environment.OSVersion.VersionString}, {(Environment.Is64BitOperatingSystem ? "64" : "32")}-bit");
        if (GraphicsInfo is not null) sb.AppendLine($"Graphics: {GraphicsInfo}");
        sb.AppendLine($"Game found: {(GameRoot is null ? "no" : "yes")}");
        if (OpenMap is not null) sb.AppendLine($"Open map: {OpenMap}");
        if (problem is not null) sb.AppendLine().AppendLine("Problem: " + problem);
        if (ex is not null) sb.AppendLine().AppendLine(ex.ToString());
        sb.AppendLine().AppendLine("Last messages:");
        lock (Recent) foreach (var l in Recent) sb.AppendLine(l);
        return Clean(sb.ToString());
    }

    public static string Clean(string text)
    {
        if (GameRoot is { Length: > 3 } g) text = text.Replace(g, "<game>", StringComparison.OrdinalIgnoreCase).Replace(g.Replace('\\', '/'), "<game>", StringComparison.OrdinalIgnoreCase);
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length > 3) text = text.Replace(home, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase).Replace(home.Replace('\\', '/'), "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        text = text.Replace(Environment.UserName, "<user>", StringComparison.OrdinalIgnoreCase);
        return text;
    }

    /// <summary>An error message with a "Copy problem report" button.</summary>
    public static void Show(IWin32Window? owner, string message, Exception? ex = null)
    {
        using var f = new Form { Text = "Resident Evil 5 The World", Width = 560, Height = 240, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = owner is null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false };
        var text = new Label { Left = 16, Top = 16, Width = 510, Height = 120, Text = message };
        var copy = new Button { Left = 16, Top = 150, Width = 190, Height = 30, Text = "Copy problem report" };
        copy.Click += (_, _) => { Clipboard.SetText(Build(message, ex)); copy.Text = "Copied: paste it when asking for help"; copy.Width = 300; };
        var ok = new Button { Left = 436, Top = 150, Width = 90, Height = 30, Text = "OK", DialogResult = DialogResult.OK };
        f.Controls.AddRange([text, copy, ok]); f.AcceptButton = ok;
        Theme.Apply(f);
        f.ShowDialog(owner);
    }
}
