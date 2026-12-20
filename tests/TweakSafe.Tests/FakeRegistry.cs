using TweakSafe.Core.Model;
using TweakSafe.Core.Platform;

namespace TweakSafe.Tests;

/// <summary>In-memory registry. Keys are tracked explicitly so key creation and cleanup can be tested.</summary>
internal sealed class FakeRegistry : IRegistry
{
    private readonly HashSet<RegKeyPath> _keys = [];
    private readonly Dictionary<(RegKeyPath, string), RegValue> _values = [];

    /// <summary>Writes to keys under this path throw, to simulate Windows refusing a change.</summary>
    public RegKeyPath? DenyWritesUnder { get; set; }

    public FakeRegistry WithKey(string path)
    {
        for (RegKeyPath? k = RegKeyPath.Parse(path); k is not null; k = k.Parent) _keys.Add(k);
        return this;
    }

    public FakeRegistry With(string path, string name, RegValue value)
    {
        WithKey(path);
        _values[(RegKeyPath.Parse(path), name.ToUpperInvariant())] = value;
        return this;
    }

    public bool KeyExists(RegKeyPath key) => _keys.Contains(key);

    public RegValue? GetValue(RegKeyPath key, string name) =>
        _values.TryGetValue((key, name.ToUpperInvariant()), out var v) ? v : null;

    public void SetValue(RegKeyPath key, string name, RegValue value)
    {
        if (DenyWritesUnder is { } deny && deny.Contains(key))
            throw new UnauthorizedAccessException($"Access to {key} is denied.");
        for (RegKeyPath? k = key; k is not null; k = k.Parent) _keys.Add(k);
        _values[(key, name.ToUpperInvariant())] = value;
    }

    public void DeleteValue(RegKeyPath key, string name) => _values.Remove((key, name.ToUpperInvariant()));

    public bool IsKeyEmpty(RegKeyPath key) =>
        !_values.Keys.Any(v => v.Item1 == key) && !_keys.Any(k => k.Parent == key);

    public void DeleteEmptyKey(RegKeyPath key)
    {
        if (IsKeyEmpty(key)) _keys.Remove(key);
    }

    public int ValueCount => _values.Count;
}
