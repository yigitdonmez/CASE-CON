namespace ProjectTrust.App.Services;

/// <summary>Tiny debug log (app data folder) used to diagnose crashes during development.</summary>
public static class DevLog
{
    static readonly object Gate = new();
    public static string PathName => System.IO.Path.Combine(FileSystem.AppDataDirectory, "trust-dev.log");

    public static void Write(string line)
    {
#if DEBUG
        try
        {
            lock (Gate) File.AppendAllText(PathName, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}");
        }
        catch { }
#endif
    }
}
