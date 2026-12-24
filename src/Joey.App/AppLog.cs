using System.Text;

/// <summary>What the game writes to the terminal also goes to <c>user/yami.log</c>, of the last run: the released Windows copy has no terminal.</summary>
static class AppLog
{
    public static void Start(string folder)
    {
        StreamWriter log;
        try
        {
            Directory.CreateDirectory(folder);
            log = new(new FileStream(Path.Combine(folder, "yami.log"), FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; } // another copy of the game has it, or the folder is read-only
        var file = TextWriter.Synchronized(log);
        file.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {Joey.Online.OnlineIdentity.Build} {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
        Console.SetOut(new Both(Console.Out, file));
        Console.SetError(new Both(Console.Error, file));
        AppDomain.CurrentDomain.UnhandledException += (_, e) => file.WriteLine(e.ExceptionObject);
    }

    private sealed class Both(TextWriter terminal, TextWriter file) : TextWriter
    {
        public override Encoding Encoding => terminal.Encoding;
        public override void Write(char value) { terminal.Write(value); Keep(() => file.Write(value)); }
        public override void Write(string? value) { terminal.Write(value); Keep(() => file.Write(value)); }
        public override void WriteLine(string? value) { terminal.WriteLine(value); Keep(() => file.WriteLine(value)); }
        public override void Flush() => terminal.Flush();

        /// <summary>A full disk must not stop the game.</summary>
        private static void Keep(Action write) { try { write(); } catch (IOException) { } }
    }
}
