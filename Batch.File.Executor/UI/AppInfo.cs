using System.Globalization;
using System.Reflection;

namespace Batch.File.Executor.UI;

/// <summary>Version and release date, read from the assembly (set in the .csproj).</summary>
public static class AppInfo
{
    public const string Author = "Santhosh Balaji Ramesh";

    private static readonly Assembly Assembly = typeof(AppInfo).Assembly;

    /// <summary>"2026.12-1" – the informational version without the "+commit" suffix.</summary>
    public static string Version
    {
        get
        {
            var version = Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                          ?? Assembly.GetName().Version?.ToString() ?? "dev";
            var plus = version.IndexOf('+');
            return plus >= 0 ? version[..plus] : version;
        }
    }

    /// <summary>Build time, stored as the "ReleaseDate" assembly metadata.</summary>
    public static DateTime? ReleaseDateUtc
    {
        get
        {
            var value = Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "ReleaseDate")?.Value;
            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date)
                ? date
                : null;
        }
    }
}
