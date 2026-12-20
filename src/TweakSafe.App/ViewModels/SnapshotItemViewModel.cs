using TweakSafe.App.Mvvm;
using TweakSafe.Core.Engine;
using TweakSafe.Core.Localization;
using TweakSafe.Core.Model;

namespace TweakSafe.App.ViewModels;

public sealed class SnapshotItemViewModel(Snapshot snapshot, IReadOnlyDictionary<string, Tweak> tweaks) : ObservableObject
{
    private static Loc L => Loc.Instance;

    public Snapshot Snapshot { get; } = snapshot;
    public bool IsUndone => Snapshot.Undone;
    public bool CanUndo => !Snapshot.Undone && Snapshot.Kind == SnapshotKind.Change;
    public bool IsUndoEntry => Snapshot.Kind == SnapshotKind.Undo;
    public string When => Snapshot.CreatedAt.ToLocalTime().ToString("g", System.Globalization.CultureInfo.GetCultureInfo(L.Language));

    public string Summary => Snapshot.Kind == SnapshotKind.Undo
        ? L["history.undoSummary"]
        : L.Format("history.changeSummary", Snapshot.EnabledTweaks.Count, Snapshot.DisabledTweaks.Count);

    public string UndoAccessibleName => $"{L["history.undo"]}: {When}, {Summary}";

    public string Values => L.Format("history.values", Snapshot.Entries.Count);

    /// <summary>Titles of the tweaks involved, in the current language.</summary>
    public string Details => string.Join(" • ", Snapshot.Entries
        .Select(e => e.TweakId).Distinct()
        .Select(id => tweaks.TryGetValue(id, out var t) ? t.Text(L.Language).Title : id));
}
