using System.Runtime.Versioning;
using Microsoft.Win32;
using TweakSafe.Core.Model;
using Win32Kind = Microsoft.Win32.RegistryValueKind;

namespace TweakSafe.Core.Platform;

/// <summary>The real Windows registry, always in the 64-bit view.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsRegistry : IRegistry
{
    private static RegistryKey Base(RegHive hive) => RegistryKey.OpenBaseKey(
        hive == RegHive.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine,
        Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default);

    private static RegistryKey? Open(RegKeyPath key, bool writable = false)
    {
        using var root = Base(key.Hive);
        return root.OpenSubKey(key.SubKey, writable);
    }

    public bool KeyExists(RegKeyPath key)
    {
        using var k = Open(key);
        return k is not null;
    }

    public RegValue? GetValue(RegKeyPath key, string name)
    {
        using var k = Open(key);
        if (k is null) return null;
        var raw = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (raw is null) return null;
        return k.GetValueKind(name) switch
        {
            Win32Kind.DWord => RegValue.DWord(unchecked((uint)(int)raw)),
            Win32Kind.QWord => RegValue.QWord(unchecked((ulong)(long)raw)),
            Win32Kind.String => RegValue.String((string)raw),
            Win32Kind.ExpandString => RegValue.ExpandString((string)raw),
            // Kinds TweakSafe never writes (binary, multi-string): report as text so a
            // mismatch is visible, but the engine will refuse to overwrite blindly.
            var other => new RegValue(RegValueKind.String, 0, $"<{other}>"),
        };
    }

    public void SetValue(RegKeyPath key, string name, RegValue value)
    {
        using var root = Base(key.Hive);
        using var k = root.CreateSubKey(key.SubKey, writable: true);
        switch (value.Kind)
        {
            case RegValueKind.DWord: k.SetValue(name, unchecked((int)(uint)value.Number), Win32Kind.DWord); break;
            case RegValueKind.QWord: k.SetValue(name, value.Number, Win32Kind.QWord); break;
            case RegValueKind.String: k.SetValue(name, value.Text ?? "", Win32Kind.String); break;
            case RegValueKind.ExpandString: k.SetValue(name, value.Text ?? "", Win32Kind.ExpandString); break;
        }
    }

    public void DeleteValue(RegKeyPath key, string name)
    {
        using var k = Open(key, writable: true);
        k?.DeleteValue(name, throwOnMissingValue: false);
    }

    public bool IsKeyEmpty(RegKeyPath key)
    {
        using var k = Open(key);
        return k is null || (k.ValueCount == 0 && k.SubKeyCount == 0);
    }

    public void DeleteEmptyKey(RegKeyPath key)
    {
        if (!IsKeyEmpty(key)) return;
        using var root = Base(key.Hive);
        root.DeleteSubKey(key.SubKey, throwOnMissingSubKey: false);
    }
}
