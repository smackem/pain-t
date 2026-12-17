using System.Text.Json;
using PainT.Core.Persistence;

namespace PainT.App.Services;

/// <summary>User preferences stored as JSON in the per-user application data folder.</summary>
public sealed class AppSettings
{
    public const int MinHistoryBudgetMb = 16;
    public const int MaxHistoryBudgetMb = 8192;

    /// <summary>Memory budget for undo/redo, in MiB (FR-14). At least 20 steps are always kept.</summary>
    public int HistoryBudgetMb { get; set; } = 512;

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PainT", "settings.json");

    public long HistoryBudgetBytes => (long)Math.Clamp(HistoryBudgetMb, MinHistoryBudgetMb, MaxHistoryBudgetMb) * 1024 * 1024;

    public static AppSettings Load(string? path = null)
    {
        try
        {
            string file = path ?? DefaultPath;
            if (File.Exists(file))
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file));
                if (settings != null)
                {
                    settings.HistoryBudgetMb = Math.Clamp(settings.HistoryBudgetMb, MinHistoryBudgetMb, MaxHistoryBudgetMb);
                    return settings;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Fall back to defaults when the file is unreadable or malformed.
        }

        return new AppSettings();
    }

    public void Save(string? path = null)
    {
        string file = path ?? DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        AtomicFile.WriteAllBytes(file, JsonSerializer.SerializeToUtf8Bytes(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
