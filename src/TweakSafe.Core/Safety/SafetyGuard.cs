using TweakSafe.Core.Model;

namespace TweakSafe.Core.Safety;

/// <summary>
/// The hard "never touch" list. It is checked twice: when the catalog loads (a tweak that
/// breaks a rule is rejected) and again right before every single registry write.
/// Changing this file is the only way to widen what TweakSafe can touch, so it is easy to audit.
/// </summary>
public static class SafetyGuard
{
    /// <summary>TweakSafe only writes below these keys. Everything else (HKLM\SYSTEM, drivers, services, boot) is off-limits.</summary>
    public static readonly IReadOnlyList<RegKeyPath> AllowedRoots =
    [
        RegKeyPath.Parse(@"HKCU\Software"),
        RegKeyPath.Parse(@"HKCU\Control Panel"),
        RegKeyPath.Parse(@"HKCU\System\GameConfigStore"),
        RegKeyPath.Parse(@"HKLM\SOFTWARE"),
    ];

    /// <summary>Areas that stay untouched even inside an allowed root, with the reason.</summary>
    public static readonly IReadOnlyList<(RegKeyPath Key, string Reason)> BlockedKeys =
    [
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Policies\Microsoft\Windows Defender"), "Microsoft Defender"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows Defender"), "Microsoft Defender"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows Defender Security Center"), "Windows Security"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Policies\Microsoft\Windows Defender Security Center"), "Windows Security"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Microsoft Antimalware"), "Antimalware"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"), "Windows Update"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\WindowsUpdate"), "Windows Update"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate"), "Windows Update"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization"), "Windows Update delivery"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System"), "UAC and sign-in policy"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon"), "Sign-in (Winlogon)"),
        (RegKeyPath.Parse(@"HKCU\Software\Microsoft\Windows NT\CurrentVersion\Winlogon"), "Sign-in (Winlogon)"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options"), "Program launch hooks"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run"), "Startup programs"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce"), "Startup programs"),
        (RegKeyPath.Parse(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run"), "Startup programs"),
        (RegKeyPath.Parse(@"HKCU\Software\Microsoft\Windows\CurrentVersion\RunOnce"), "Startup programs"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Policies\Microsoft\FVE"), "BitLocker"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Policies\Microsoft\WindowsFirewall"), "Firewall"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore"), "System Restore"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore"), "System Restore"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Classes"), "File associations and COM"),
        (RegKeyPath.Parse(@"HKCU\Software\Classes"), "File associations and COM"),
        (RegKeyPath.Parse(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts"), "Default apps"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Appx"), "Installed apps"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Policies\Microsoft\Windows\Appx"), "Installed apps"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Policies\Microsoft\WindowsStore"), "Microsoft Store"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing"), "Windows servicing"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Microsoft\Cryptography"), "Cryptography"),
        (RegKeyPath.Parse(@"HKLM\SOFTWARE\Policies\Microsoft\Windows\DeviceGuard"), "Core isolation / VBS"),
    ];

    /// <summary>
    /// Exact keys that are allowed even though a parent is blocked. Each one is a well known,
    /// self-contained setting with no side effects.
    /// </summary>
    public static readonly IReadOnlyList<RegKeyPath> Exceptions =
    [
        // Windows 11 classic right-click menu: an empty per-user COM override, removed on undo.
        RegKeyPath.Parse(@"HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32"),
    ];

    /// <summary>Value names that are refused anywhere, because they switch off a security feature.</summary>
    public static readonly IReadOnlySet<string> BlockedValueNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "EnableLUA", "ConsentPromptBehaviorAdmin", "ConsentPromptBehaviorUser", "PromptOnSecureDesktop",
        "FilterAdministratorToken", "EnableSmartScreen", "SmartScreenEnabled", "ShellSmartScreenLevel",
        "DisableAntiSpyware", "DisableRealtimeMonitoring", "DisableAntiVirus", "AutoRestartShell",
    };

    /// <summary>Returns null when the write is allowed, or the reason it is refused.</summary>
    public static string? WhyBlocked(RegKeyPath key, string valueName)
    {
        if (BlockedValueNames.Contains(valueName))
            return $"'{valueName}' controls a security feature";

        if (Exceptions.Contains(key))
            return null;

        if (!AllowedRoots.Any(r => r.Contains(key)))
            return $"{key} is outside the areas TweakSafe may change";

        foreach (var (blocked, reason) in BlockedKeys)
            if (blocked.Contains(key))
                return $"{key} belongs to {reason}";

        return null;
    }

    public static void EnsureAllowed(RegKeyPath key, string valueName)
    {
        var why = WhyBlocked(key, valueName);
        if (why is not null)
            throw new BlockedChangeException(why);
    }
}

public sealed class BlockedChangeException(string message) : InvalidOperationException(message);
