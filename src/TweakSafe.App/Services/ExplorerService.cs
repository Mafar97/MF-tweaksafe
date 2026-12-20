using System.Diagnostics;
using System.IO;

namespace TweakSafe.App.Services;

/// <summary>Restarts the Windows shell so taskbar and Explorer tweaks show up without signing out.</summary>
public static class ExplorerService
{
    public static async Task RestartAsync()
    {
        foreach (var p in Process.GetProcessesByName("explorer"))
        {
            try { p.Kill(); p.WaitForExit(5000); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            finally { p.Dispose(); }
        }

        // Windows normally restarts the shell by itself. Only start it if it did not come back,
        // so it is not started from this elevated process unless needed.
        for (var i = 0; i < 20; i++)
        {
            await Task.Delay(250);
            if (Process.GetProcessesByName("explorer").Length > 0) return;
        }
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"))
        {
            UseShellExecute = true,
        });
    }

    public static void OpenFolder(string path) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });

    public static void OpenUrl(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
