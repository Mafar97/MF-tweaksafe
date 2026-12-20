using TweakSafe.Core.Catalog;
using TweakSafe.Core.Engine;
using TweakSafe.Core.Model;

namespace TweakSafe.Tests;

public sealed class EngineTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "tweaksafe-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRegistry _reg = new();
    private readonly TweakEngine _engine;

    private static Tweak Make(string json) => TweakCatalog.Parse(json);

    private static readonly Tweak Simple = Make(CatalogTests.Sample);

    private static readonly Tweak NewKey = Make(CatalogTests.Sample
        .Replace(@"HKCU\\Software\\Test", @"HKCU\\Software\\Brand\\New\\Deep")
        .Replace("privacy.sample", "privacy.newkey"));

    public EngineTests()
    {
        _engine = new TweakEngine(_reg, new SnapshotStore(_dir), 26100);
        _reg.WithKey(@"HKCU\Software");
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Plan_writes_nothing()
    {
        _reg.With(@"HKCU\Software\Test", "Value", RegValue.DWord(1));
        var plan = _engine.Plan([new TweakAction(Simple, true)]);
        Assert.Single(plan);
        Assert.Equal(RegValue.DWord(1), plan[0].Current);
        Assert.Equal(RegValue.DWord(0), plan[0].New);
        Assert.Equal(TweakState.Off, _engine.GetState(Simple));
        Assert.Empty(_engine.Store.LoadAll());
    }

    [Fact]
    public void Apply_then_undo_restores_the_exact_previous_value()
    {
        _reg.With(@"HKCU\Software\Test", "Value", RegValue.DWord(7)); // a non-default value set by the user

        var r = _engine.Apply([new TweakAction(Simple, true)]);
        Assert.True(r.Success);
        Assert.Equal(TweakState.On, _engine.GetState(Simple));

        var undo = _engine.Undo(r.Snapshot!, [Simple]);
        Assert.True(undo.Success);
        Assert.Equal(RegValue.DWord(7), _reg.GetValue(RegKeyPath.Parse(@"HKCU\Software\Test"), "Value"));
        Assert.True(_engine.Store.LoadAll().Single(s => s.Id == r.Snapshot!.Id).Undone);
    }

    [Fact]
    public void Turning_off_restores_original_value_not_the_default()
    {
        _reg.With(@"HKCU\Software\Test", "Value", RegValue.DWord(7));
        _engine.Apply([new TweakAction(Simple, true)]);
        _engine.Apply([new TweakAction(Simple, false)]);
        Assert.Equal(RegValue.DWord(7), _reg.GetValue(RegKeyPath.Parse(@"HKCU\Software\Test"), "Value"));
    }

    [Fact]
    public void Turning_off_without_history_uses_windows_default()
    {
        _reg.With(@"HKCU\Software\Test", "Value", RegValue.DWord(0)); // set by another tool
        Assert.Equal(TweakState.On, _engine.GetState(Simple));
        _engine.Apply([new TweakAction(Simple, false)]);
        Assert.Equal(RegValue.DWord(1), _reg.GetValue(RegKeyPath.Parse(@"HKCU\Software\Test"), "Value"));
    }

    [Fact]
    public void Keys_created_by_a_tweak_are_removed_on_undo()
    {
        var r = _engine.Apply([new TweakAction(NewKey, true)]);
        Assert.True(_reg.KeyExists(RegKeyPath.Parse(@"HKCU\Software\Brand\New\Deep")));
        Assert.Equal(@"HKCU\Software\Brand", r.Snapshot!.Entries[0].CreatedKey);

        _engine.Undo(r.Snapshot!, [NewKey]);
        Assert.False(_reg.KeyExists(RegKeyPath.Parse(@"HKCU\Software\Brand")));
        Assert.True(_reg.KeyExists(RegKeyPath.Parse(@"HKCU\Software")));
    }

    [Fact]
    public void Created_keys_are_kept_if_something_else_was_added_to_them()
    {
        var r = _engine.Apply([new TweakAction(NewKey, true)]);
        _reg.With(@"HKCU\Software\Brand", "SomethingElse", RegValue.String("keep me"));
        _engine.Undo(r.Snapshot!, [NewKey]);
        Assert.False(_reg.KeyExists(RegKeyPath.Parse(@"HKCU\Software\Brand\New")));
        Assert.Equal(RegValue.String("keep me"), _reg.GetValue(RegKeyPath.Parse(@"HKCU\Software\Brand"), "SomethingElse"));
    }

    [Fact]
    public void A_refused_write_rolls_everything_back()
    {
        var other = Make(CatalogTests.Sample.Replace("privacy.sample", "privacy.other").Replace("\"Value\"", "\"Other\""));
        var locked = Make(CatalogTests.Sample.Replace("privacy.sample", "privacy.locked")
            .Replace(@"HKCU\\Software\\Test", @"HKCU\\Software\\Locked"));
        _reg.With(@"HKCU\Software\Test", "Other", RegValue.DWord(1));
        _reg.DenyWritesUnder = RegKeyPath.Parse(@"HKCU\Software\Locked");

        var r = _engine.Apply([new TweakAction(other, true), new TweakAction(locked, true)]);

        Assert.False(r.Success);
        Assert.True(r.RolledBack);
        Assert.Equal(RegValue.DWord(1), _reg.GetValue(RegKeyPath.Parse(@"HKCU\Software\Test"), "Other"));
        Assert.Empty(_engine.Store.LoadAll());
    }

    [Fact]
    public void Undo_everything_returns_to_the_state_before_first_use()
    {
        _reg.With(@"HKCU\Software\Test", "Value", RegValue.DWord(5));
        _engine.Apply([new TweakAction(Simple, true)]);
        _engine.Apply([new TweakAction(Simple, false)]);
        _engine.Apply([new TweakAction(Simple, true), new TweakAction(NewKey, true)]);

        var r = _engine.UndoEverything([Simple, NewKey]);

        Assert.True(r.Success);
        Assert.Equal(RegValue.DWord(5), _reg.GetValue(RegKeyPath.Parse(@"HKCU\Software\Test"), "Value"));
        Assert.False(_reg.KeyExists(RegKeyPath.Parse(@"HKCU\Software\Brand")));
    }

    [Fact]
    public void Snapshot_is_saved_with_a_reg_file()
    {
        _reg.WithKey(@"HKCU\Software\Test");
        var r = _engine.Apply([new TweakAction(Simple, true)]);
        var reg = File.ReadAllText(Path.Combine(_dir, r.Snapshot!.Id + ".reg"));
        Assert.Contains("Windows Registry Editor Version 5.00", reg);
        Assert.Contains("\"Value\"=-", reg); // value did not exist before, so restoring deletes it
    }

    [Fact]
    public void Unsupported_tweaks_are_skipped()
    {
        var old = new TweakEngine(_reg, new SnapshotStore(_dir), 19045);
        var win11Only = Simple with { MinBuild = 22000 };
        Assert.Equal(TweakState.Unsupported, old.GetState(win11Only));
        Assert.Empty(old.Plan([new TweakAction(win11Only, true)]));
    }

    [Fact]
    public void Undoing_an_undo_reapplies_the_change()
    {
        var first = _engine.Apply([new TweakAction(NewKey, true)]);
        var undo = _engine.Undo(first.Snapshot!, [NewKey]);
        _engine.Undo(undo.Snapshot!, [NewKey]);
        Assert.Equal(TweakState.On, _engine.GetState(NewKey));
    }
}
