using System.Text.Json;
using System.Text.Json.Serialization;

namespace Batch.File.Executor.Service;

public enum AppTheme { Dark, Light }

/// <summary>User preferences, stored as settings.json in the data folder.</summary>
public class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public AppTheme Theme { get; set; } = AppTheme.Dark;

    public static string FilePath => Path.Combine(AppPaths.DataDirectory, "settings.json");

    /// <summary>Returns defaults when the file is missing or unreadable.</summary>
    public static AppSettings Load()
    {
        try
        {
            if (System.IO.File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<AppSettings>(System.IO.File.ReadAllText(FilePath), JsonOptions) ?? new AppSettings();
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // fall back to defaults
        }
        return new AppSettings();
    }

    public void Save()
    {
        AppPaths.EnsureDataDirectory();
        System.IO.File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
    }
}
