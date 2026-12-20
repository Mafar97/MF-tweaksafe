using TweakSafe.Core.Model;

namespace TweakSafe.Core.Platform;

/// <summary>
/// The only door to the registry. The engine never calls Microsoft.Win32 directly,
/// which keeps the logic testable with an in-memory fake.
/// </summary>
public interface IRegistry
{
    bool KeyExists(RegKeyPath key);

    /// <summary>Returns null when the value (or its key) does not exist.</summary>
    RegValue? GetValue(RegKeyPath key, string name);

    /// <summary>Writes the value, creating the key and its parents when needed.</summary>
    void SetValue(RegKeyPath key, string name, RegValue value);

    /// <summary>Removes the value. Does nothing when it is already absent.</summary>
    void DeleteValue(RegKeyPath key, string name);

    /// <summary>True when the key has no values and no sub keys.</summary>
    bool IsKeyEmpty(RegKeyPath key);

    /// <summary>Deletes an empty key. Never deletes a key with content.</summary>
    void DeleteEmptyKey(RegKeyPath key);
}
