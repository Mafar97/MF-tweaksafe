using System.Text.Json;
using System.Text.Json.Serialization;

namespace TweakSafe.Core.Engine;

/// <summary>
/// Keeps snapshots as JSON files (plus a .reg twin) in a folder, by default
/// %LOCALAPPDATA%\MF TweakSafe\snapshots. Nothing is ever sent anywhere.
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

    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MF TweakSafe", "snapshots");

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
