namespace RE5Editor.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetColorMode(SystemColorMode.Dark);
        _selfCheck = args.Contains("--capture");
        Application.ThreadException += (_, e) => Report(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Report(e.ExceptionObject as Exception);
        Application.Run(new MainForm(args));
    }

    private static bool _selfCheck;

    private static void Report(Exception? ex)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.Folder);
            File.AppendAllText(Path.Combine(AppSettings.Folder, "crash.log"), $"{DateTime.Now:O}\n{ex}\n\n");
        }
        catch (IOException) { /* the crash log itself is best-effort; the dialog below still informs the user */ }
        if (_selfCheck) { Console.Error.WriteLine(ex); Environment.Exit(3); }
        ProblemReport.Show(null, $"Something went wrong: {ex?.Message}\n\nYour unsaved work is kept and can be recovered next time you start the editor. "
                                 + "If it keeps happening, copy the problem report and paste it when asking for help.", ex);
    }
}
