namespace TweakSafe.App.ViewModels;

/// <summary>What the review window returns when the user clicks Apply.</summary>
public sealed record ReviewDecision(bool CreateRestorePoint);

/// <summary>One registry value in the review list, already formatted for display.</summary>
public sealed record ReviewRow(string TweakTitle, bool IsModerate, string Key, string Name, string Current, string New);

/// <summary>Windows the view model can open, kept behind an interface so the logic does not depend on WPF windows.</summary>
public interface IDialogs
{
    ReviewDecision? Review(IReadOnlyList<ReviewRow> rows, int tweakCount, bool createRestorePointDefault);
    bool Confirm(string message);
}
