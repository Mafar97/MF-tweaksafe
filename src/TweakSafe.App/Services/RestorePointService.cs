using System.Diagnostics;

namespace TweakSafe.App.Services;

public enum RestorePointOutcome { Created, SkippedRecent, Failed }

/// <summary>
/// Creates a Windows restore point with the built-in Checkpoint-Computer cmdlet.
/// Windows allows one restore point per 24 hours by default; TweakSafe respects that
/// and does not change the System Restore settings.
/// </summary>
public static class RestorePointService
{
    public static async Task<(RestorePointOutcome Outcome, string Detail)> CreateAsync(string description)
    {
        const string script =
            "$ErrorActionPreference='Stop';" +
            "Checkpoint-Computer -Description $env:TS_RP_DESC -RestorePointType MODIFY_SETTINGS -WarningVariable w -WarningAction SilentlyContinue;" +
            "if ($w) { 'SKIPPED' } else { 'CREATED' }";

        var psi = new ProcessStartInfo("powershell.exe")
        {
            ArgumentList = { "-NoProfile", "-NonInteractive", "-Command", script },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.Environment["TS_RP_DESC"] = description;

        try
        {
            using var p = Process.Start(psi)!;
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            await p.WaitForExitAsync(timeout.Token);
            var output = (await stdout).Trim();
            if (p.ExitCode == 0 && output.EndsWith("SKIPPED", StringComparison.Ordinal))
                return (RestorePointOutcome.SkippedRecent, "");
            if (p.ExitCode == 0 && output.EndsWith("CREATED", StringComparison.Ordinal))
                return (RestorePointOutcome.Created, "");
            var err = (await stderr).Trim();
            return (RestorePointOutcome.Failed, FirstLine(err.Length > 0 ? err : output));
        }
        catch (Exception ex) when (ex is OperationCanceledException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return (RestorePointOutcome.Failed, ex.Message);
        }
    }

    private static string FirstLine(string s)
    {
        var line = s.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "";
        return line.Length > 160 ? line[..160] + "…" : line;
    }
}
