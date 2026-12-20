namespace TweakSafe.Core.Platform;

public static class WindowsInfo
{
    /// <summary>Windows build number, e.g. 19045 (Windows 10 22H2) or 26100 (Windows 11 24H2).</summary>
    public static int Build => Environment.OSVersion.Version.Build;

    public static bool IsWindows11 => OperatingSystem.IsWindows() && Build >= 22000;
}
