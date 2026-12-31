# Code map

```
src/
  TweakSafe.Core/            No UI. Runs and tests on any OS.
    Tweaks/<category>/*.json   The tweaks. Data only, embedded in the .exe.
    Localization/*.json        Interface text, one file per language.
    Catalog/                   Loads + validates tweak JSON (TweakCatalog.cs).
    Safety/SafetyGuard.cs      What may never be touched. Checked at load and before every write.
    Engine/
      TweakEngine.cs           Plan (dry run) → safety check → snapshot to disk → write → rollback on error.
      SnapshotStore.cs         Snapshots as JSON in %LOCALAPPDATA%\MFR TweakSafe\snapshots.
      RegFileWriter.cs         The .reg twin of each snapshot.
    Platform/
      IRegistry.cs             The only door to the registry.
      WindowsRegistry.cs       Real implementation (64-bit view).
    Model/                     Tweak, RegistryChange, RegValue, RegKeyPath, enums.
  TweakSafe.App/             WPF app (Fluent theme, follows Windows light/dark).
    Views/                     MainWindow (menu, cards, history, about), ReviewWindow (the dry run).
    ViewModels/                MainViewModel (filters, pending changes, apply/undo), item view models.
    Services/                  Restore point, Explorer restart, settings.
tests/TweakSafe.Tests/       Catalog rules + engine behaviour with an in-memory registry.
tools/TweakDocs/             Generates docs/TWEAKS.md.
tools/screenshots/           UI Automation script used by CI to take screenshots.
```

## How an apply works

1. The user flips switches. Nothing is written; cards show "Will turn on/off".
2. **Review** calls `TweakEngine.Plan`, which reads current values and lists every value that would change.
3. Optional restore point (`Checkpoint-Computer`).
4. `TweakEngine.Apply`:
   - every value goes through `SafetyGuard.EnsureAllowed`;
   - a `Snapshot` with the before/after of each value (and which keys had to be created) is **saved to disk first**;
   - values are written; if any write fails, the ones already written are restored and the snapshot is deleted.
5. **Undo** replays the snapshot's "before" values (itself as a new snapshot, so it can be inspected) and removes keys the tweak created, only if they are empty.
6. **Turning a tweak off** restores the value from the first snapshot that ever touched it; without one, the tweak's `default`.
