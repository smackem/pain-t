namespace PainT.App.Services;

/// <summary>Appends unexpected errors to a log file in the per-user application data folder.</summary>
public static class CrashLog
{
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PainT", "crash.log");

    /// <summary>Writes the exception to the log. Never throws.</summary>
    public static string? Write(Exception exception, string? path = null)
    {
        try
        {
            string file = path ?? DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            File.AppendAllText(file, $"[{DateTime.UtcNow:O}] {exception}{Environment.NewLine}{Environment.NewLine}");
            return file;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
