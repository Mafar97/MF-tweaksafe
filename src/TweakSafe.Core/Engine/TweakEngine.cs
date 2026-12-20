using TweakSafe.Core.Model;
using TweakSafe.Core.Platform;
using TweakSafe.Core.Safety;

namespace TweakSafe.Core.Engine;

/// <summary>
/// Reads tweak state, plans changes, and applies or undoes them. The order is always:
/// plan → safety check → save snapshot to disk → write → on any error, roll back.
/// </summary>
public sealed class TweakEngine(IRegistry registry, SnapshotStore store, int windowsBuild, TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public int WindowsBuild => windowsBuild;
    public SnapshotStore Store => store;

    // ---------- Reading ----------

    public TweakState GetState(Tweak tweak)
    {
        if (!tweak.SupportsBuild(windowsBuild))
            return TweakState.Unsupported;
        var matches = tweak.Changes.Count(c => registry.GetValue(c.Key, c.Name) == c.Target);
        return matches == 0 ? TweakState.Off
             : matches == tweak.Changes.Count ? TweakState.On
             : TweakState.Partial;
    }

    // ---------- Planning (the "simulate" step: nothing is written) ----------

    /// <summary>Every value the actions would change, with its current and new value. No-ops are left out.</summary>
    public IReadOnlyList<PlannedChange> Plan(IEnumerable<TweakAction> actions)
    {
        var history = store.LoadAll();
        var plan = new List<PlannedChange>();
        var seen = new HashSet<(RegKeyPath, string)>();

        foreach (var (tweak, enable) in actions)
        {
            if (!tweak.SupportsBuild(windowsBuild)) continue;
            foreach (var c in tweak.Changes)
            {
                if (!seen.Add((c.Key, c.Name.ToUpperInvariant())))
                    throw new InvalidOperationException($"Two selected tweaks change {c.Key}\\{c.DisplayName}.");

                var current = registry.GetValue(c.Key, c.Name);
                string? createdKey = null;
                RegValue? target;
                if (enable)
                {
                    target = c.Target;
                }
                else
                {
                    // Turning off: put back what was there before TweakSafe first touched it.
                    // Without history, fall back to the Windows default from the tweak file.
                    var original = FindOriginal(history, c.Key, c.Name);
                    target = original is not null ? original.Before : c.Default;
                    createdKey = original?.CreatedKey;
                }
                var change = new PlannedChange(tweak.Id, c.Key, c.Name, current, target, createdKey);
                if (!change.IsNoOp) plan.Add(change);
            }
        }
        return plan;
    }

    /// <summary>The plan that would undo <paramref name="snapshot"/>.</summary>
    public IReadOnlyList<PlannedChange> PlanUndo(Snapshot snapshot) =>
        snapshot.Entries
            .Select(e => new PlannedChange(e.TweakId, e.KeyPath, e.Name,
                registry.GetValue(e.KeyPath, e.Name), e.Before, e.CreatedKey))
            .Where(p => !p.IsNoOp || p.CreatedKeyToRemove is not null)
            .ToList();

    /// <summary>The plan that puts every value TweakSafe ever touched back to its original state.</summary>
    public IReadOnlyList<PlannedChange> PlanUndoEverything()
    {
        var history = store.LoadAll();
        return history
            .SelectMany(s => s.Entries)
            .GroupBy(e => (e.KeyPath, e.Name.ToUpperInvariant()))
            .Select(g => FindOriginal(history, g.Key.KeyPath, g.First().Name)!)
            .Select(e => new PlannedChange(e.TweakId, e.KeyPath, e.Name,
                registry.GetValue(e.KeyPath, e.Name), e.Before, e.CreatedKey))
            .Where(p => !p.IsNoOp || p.CreatedKeyToRemove is not null)
            .ToList();
    }

    // ---------- Writing ----------

    public ApplyResult Apply(IReadOnlyList<TweakAction> actions)
    {
        var plan = Plan(actions);
        var restart = actions.Where(a => plan.Any(p => p.TweakId == a.Tweak.Id))
                             .Select(a => a.Tweak.Restart).DefaultIfEmpty().Max();
        return Execute(plan, SnapshotKind.Change,
            actions.Where(a => a.Enable).Select(a => a.Tweak.Id).ToList(),
            actions.Where(a => !a.Enable).Select(a => a.Tweak.Id).ToList(),
            undoOf: null, restart);
    }

    public ApplyResult Undo(Snapshot snapshot, IReadOnlyList<Tweak> catalog)
    {
        var result = Execute(PlanUndo(snapshot), SnapshotKind.Undo, [], [], snapshot.Id,
            RestartFor(snapshot.Entries.Select(e => e.TweakId), catalog));
        if (result.Success)
            store.Save(snapshot with { Undone = true });
        return result;
    }

    public ApplyResult UndoEverything(IReadOnlyList<Tweak> catalog)
    {
        var all = store.LoadAll();
        var result = Execute(PlanUndoEverything(), SnapshotKind.Undo, [], [], "*",
            RestartFor(all.SelectMany(s => s.Entries).Select(e => e.TweakId), catalog));
        if (result.Success)
            foreach (var s in all.Where(s => !s.Undone && s.Kind == SnapshotKind.Change))
                store.Save(s with { Undone = true });
        return result;
    }

    private ApplyResult Execute(
        IReadOnlyList<PlannedChange> plan, SnapshotKind kind,
        IReadOnlyList<string> enabled, IReadOnlyList<string> disabled,
        string? undoOf, RestartRequirement restart)
    {
        if (plan.Count == 0)
            return new ApplyResult(true, null, RestartRequirement.None);

        // 1. Safety check on every value before anything is written.
        foreach (var p in plan)
            SafetyGuard.EnsureAllowed(p.Key, p.Name);

        // 2. Snapshot the current state and save it to disk first.
        var entries = plan.Select(p => new SnapshotEntry(
            p.TweakId, p.Key.ToString(), p.Name, p.Current, p.New,
            p.New is not null ? TopmostMissingKey(p.Key)?.ToString() : null)).ToList();
        var snapshot = new Snapshot(SnapshotStore.NewId(_clock.GetUtcNow()), _clock.GetLocalNow(), kind,
            enabled, disabled, entries, undoOf);
        store.Save(snapshot);

        // 3. Write. Any failure rolls back what was already written.
        var written = new List<int>();
        try
        {
            for (var i = 0; i < plan.Count; i++)
            {
                Write(plan[i].Key, plan[i].Name, plan[i].New);
                written.Add(i);
            }
            foreach (var p in plan.Where(p => p.New is null && p.CreatedKeyToRemove is not null))
                RemoveCreatedKeys(p.Key, RegKeyPath.Parse(p.CreatedKeyToRemove!));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException or BlockedChangeException)
        {
            var rolledBack = true;
            foreach (var i in Enumerable.Reverse(written))
            {
                try
                {
                    Write(entries[i].KeyPath, entries[i].Name, entries[i].Before);
                    if (entries[i].CreatedKey is { } created)
                        RemoveCreatedKeys(entries[i].KeyPath, RegKeyPath.Parse(created));
                }
                catch (Exception)
                {
                    rolledBack = false;
                }
            }
            // A clean rollback means nothing changed, so the snapshot is no longer needed.
            if (rolledBack) store.Delete(snapshot.Id);
            return new ApplyResult(false, rolledBack ? null : snapshot, RestartRequirement.None,
                $"{ex.Message}", rolledBack);
        }

        return new ApplyResult(true, snapshot, restart);
    }

    // ---------- Helpers ----------

    private void Write(RegKeyPath key, string name, RegValue? value)
    {
        SafetyGuard.EnsureAllowed(key, name); // checked again at the last moment, on purpose
        if (value is null) registry.DeleteValue(key, name);
        else registry.SetValue(key, name, value);
    }

    /// <summary>Deletes keys TweakSafe created, from the deepest up, stopping at the first one that is not empty.</summary>
    private void RemoveCreatedKeys(RegKeyPath key, RegKeyPath createdRoot)
    {
        if (!createdRoot.Contains(key)) return;
        for (RegKeyPath? k = key; k is not null && createdRoot.Contains(k); k = k.Parent)
        {
            if (!registry.KeyExists(k)) continue;
            if (!registry.IsKeyEmpty(k)) return;
            registry.DeleteEmptyKey(k);
        }
    }

    private RegKeyPath? TopmostMissingKey(RegKeyPath key)
    {
        RegKeyPath? missing = null;
        for (RegKeyPath? k = key; k is not null && !registry.KeyExists(k); k = k.Parent)
            missing = k;
        return missing;
    }

    /// <summary>The first time TweakSafe touched this value, or null if it never did.</summary>
    private static SnapshotEntry? FindOriginal(IReadOnlyList<Snapshot> history, RegKeyPath key, string name) =>
        history.SelectMany(s => s.Entries)
               .FirstOrDefault(e => e.KeyPath == key && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));

    private static RestartRequirement RestartFor(IEnumerable<string> tweakIds, IReadOnlyList<Tweak> catalog)
    {
        var ids = tweakIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return catalog.Where(t => ids.Contains(t.Id)).Select(t => t.Restart).DefaultIfEmpty().Max();
    }
}
