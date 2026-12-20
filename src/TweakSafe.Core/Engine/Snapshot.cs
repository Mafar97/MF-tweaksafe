using TweakSafe.Core.Model;

namespace TweakSafe.Core.Engine;

/// <summary>What one registry value looked like right before TweakSafe changed it.</summary>
/// <param name="TweakId">The tweak that caused the change.</param>
/// <param name="Before">The old value; null when it did not exist.</param>
/// <param name="After">The value TweakSafe wrote; null when it deleted the value.</param>
/// <param name="CreatedKey">
/// When TweakSafe had to create the key, the topmost key it created. Undo removes these
/// keys again, but only if they are empty.
/// </param>
public sealed record SnapshotEntry(
    string TweakId,
    string Key,
    string Name,
    RegValue? Before,
    RegValue? After,
    string? CreatedKey)
{
    public RegKeyPath KeyPath => RegKeyPath.Parse(Key);
}

public enum SnapshotKind
{
    /// <summary>Tweaks turned on or off from the panel.</summary>
    Change,
    /// <summary>An earlier snapshot was undone.</summary>
    Undo,
}

/// <summary>
/// Saved to disk before any write happens. If TweakSafe crashes halfway, the snapshot
/// already exists, so the change can still be undone.
/// </summary>
public sealed record Snapshot(
    string Id,
    DateTimeOffset CreatedAt,
    SnapshotKind Kind,
    IReadOnlyList<string> EnabledTweaks,
    IReadOnlyList<string> DisabledTweaks,
    IReadOnlyList<SnapshotEntry> Entries,
    string? UndoOf = null,
    bool Undone = false);
