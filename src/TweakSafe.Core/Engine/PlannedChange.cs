using TweakSafe.Core.Model;

namespace TweakSafe.Core.Engine;

/// <summary>A tweak to turn on or off.</summary>
public sealed record TweakAction(Tweak Tweak, bool Enable);

/// <summary>
/// One value TweakSafe would change, shown in the review screen before anything is written
/// (the "simulate" step). <see cref="New"/> null means the value is deleted.
/// </summary>
public sealed record PlannedChange(
    string TweakId,
    RegKeyPath Key,
    string Name,
    RegValue? Current,
    RegValue? New,
    string? CreatedKeyToRemove = null)
{
    public bool IsNoOp => Current == New;
    public string DisplayName => Name.Length == 0 ? "(Default)" : Name;
}

public sealed record ApplyResult(
    bool Success,
    Snapshot? Snapshot,
    RestartRequirement Restart,
    string? Error = null,
    bool RolledBack = false);
