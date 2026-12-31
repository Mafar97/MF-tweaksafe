using System.Text.Json;
using System.Text.Json.Serialization;

namespace TweakSafe.Core.Engine;

/// <summary>
/// Keeps snapshots as JSON files (plus a .reg twin) in a folder, by default
/// %LOCALAPPDATA%\MFR TweakSafe\snapshots. Nothing is ever sent anywhere.
/// </summary>
public sealed class SnapshotStore
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string Folder { get; }

    public SnapshotStore(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(folder);
    }

    /// <summary>
    /// Version 0.1 was called "MF TweakSafe" and kept its data in %LOCALAPPDATA%\MF TweakSafe.
    /// Moves that folder to the new name once, so backups and settings are not lost.
    /// </summary>
    public static void MigrateLegacyFolder()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var legacy = Path.Combine(root, "MF TweakSafe");
        var current = Path.Combine(root, "MFR TweakSafe");
        try
        {
            if (Directory.Exists(legacy) && !Directory.Exists(current))
                Directory.Move(legacy, current);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Leave the old folder alone; the app simply starts with an empty history.
        }
    }

    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MFR TweakSafe", "snapshots");

    public void Save(Snapshot snapshot)
    {
        var json = Path.Combine(Folder, snapshot.Id + ".json");
        var tmp = json + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(snapshot, Json));
        File.Move(tmp, json, overwrite: true);
        File.WriteAllText(Path.Combine(Folder, snapshot.Id + ".reg"),
            RegFileWriter.ToRestoreFile(snapshot), System.Text.Encoding.Unicode);
    }

    public void Delete(string id)
    {
        File.Delete(Path.Combine(Folder, id + ".json"));
        File.Delete(Path.Combine(Folder, id + ".reg"));
    }

    /// <summary>All snapshots, oldest first. Unreadable files are skipped, never deleted.</summary>
    public IReadOnlyList<Snapshot> LoadAll()
    {
        var list = new List<Snapshot>();
        foreach (var file in Directory.EnumerateFiles(Folder, "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(file), Json) is { } s)
                    list.Add(s);
            }
            catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
            {
                // A damaged file must not stop the app; it stays on disk for the user to inspect.
            }
        }
        return list.OrderBy(s => s.CreatedAt).ThenBy(s => s.Id, StringComparer.Ordinal).ToList();
    }

    public static string NewId(DateTimeOffset now) =>
        $"{now.UtcDateTime:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid().ToString("N")[..6]}";
}
