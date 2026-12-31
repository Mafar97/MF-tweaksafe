using System.IO;
using System.Text.Json;
using TweakSafe.Core.Localization;

namespace TweakSafe.App.Services;

/// <summary>Small user preferences, saved next to the backups.</summary>
public sealed class AppSettings
{
    public string Language { get; set; } = Languages.Default;
    public bool SafeOnly { get; set; }
    public bool CreateRestorePoint { get; set; } = true;
    public bool FirstRunDone { get; set; }
    public bool CheckForUpdates { get; set; } = true;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MFR TweakSafe", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Preferences are a convenience; failing to save them must never block the user.
        }
    }
}
