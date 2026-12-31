using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace TweakSafe.App.Services;

/// <summary>Result of a check. <see cref="Succeeded"/> is false when GitHub could not be reached.</summary>
public sealed record UpdateCheck(bool Succeeded, UpdateInfo? Update);

public sealed record UpdateInfo(Version Version, string Tag, string PageUrl, string ExeUrl, string ChecksumsUrl, string ExeName);

/// <summary>
/// Checks GitHub Releases for a newer version and replaces the running .exe with it.
/// This is the app's only network call. It sends no data about the PC, only a standard
/// HTTPS request to api.github.com, and can be turned off on the About page.
/// </summary>
public static class UpdateService
{
    private const string Repo = "Mafar97/MF-tweaksafe";
    private static readonly HttpClient Http = CreateClient();

    public static Version CurrentVersion =>
        typeof(UpdateService).Assembly.GetName().Version is { } v ? new Version(v.Major, v.Minor, v.Build) : new Version(0, 0, 0);

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("MFRTweakSafe-updater");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    /// <summary>Looks for a newer, non-preview release that has a build for this PC's processor.</summary>
    public static async Task<UpdateCheck> CheckAsync()
    {
        try
        {
            using var doc = JsonDocument.Parse(
                await Http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest"));
            var root = doc.RootElement;
            if (root.TryGetProperty("draft", out var d) && d.GetBoolean()) return new(true, null);
            if (root.TryGetProperty("prerelease", out var p) && p.GetBoolean()) return new(true, null);

            var tag = root.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version) || version <= CurrentVersion)
                return new(true, null);

            var arch = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "win-arm64" : "win-x64";
            string? exeUrl = null, exeName = null, sumsUrl = null;
            foreach (var a in root.GetProperty("assets").EnumerateArray())
            {
                var name = a.GetProperty("name").GetString() ?? "";
                var url = a.GetProperty("browser_download_url").GetString() ?? "";
                if (name.EndsWith($"-{arch}.exe", StringComparison.OrdinalIgnoreCase)) (exeUrl, exeName) = (url, name);
                if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase)) sumsUrl = url;
            }
            if (exeUrl is null || exeName is null || sumsUrl is null) return new(true, null);

            return new(true, new UpdateInfo(version, tag, root.GetProperty("html_url").GetString() ?? "", exeUrl, sumsUrl, exeName));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException
                                       or KeyNotFoundException or InvalidOperationException)
        {
            return new(false, null); // offline, rate limited, or repository not public
        }
    }

    /// <summary>
    /// Downloads the new .exe, checks its SHA-256 against the release's SHA256SUMS.txt,
    /// swaps it in place of the running one and starts it. Throws with a readable message on any problem;
    /// in that case the current .exe is left untouched.
    /// </summary>
    public static async Task InstallAsync(UpdateInfo update)
    {
        var current = Environment.ProcessPath ?? throw new InvalidOperationException("Unknown program path.");
        var folder = Path.GetDirectoryName(current)!;
        var download = Path.Combine(folder, $".{Path.GetFileNameWithoutExtension(current)}.download");
        var old = current + ".old";

        var sums = await Http.GetStringAsync(update.ChecksumsUrl);
        var expected = sums.Split('\n')
            .Select(l => l.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries))
            .FirstOrDefault(parts => parts.Length == 2 && parts[1].Trim().TrimStart('*') == update.ExeName)?[0]
            ?? throw new InvalidOperationException("The release has no checksum for this file.");

        await using (var src = await Http.GetStreamAsync(update.ExeUrl))
        await using (var dst = File.Create(download))
            await src.CopyToAsync(dst);

        string actual;
        await using (var f = File.OpenRead(download))
            actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(f));
        if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(download);
            throw new InvalidOperationException("The download is damaged (checksum mismatch). Nothing was changed.");
        }

        // Windows lets a running .exe be renamed but not overwritten.
        File.Delete(old);
        File.Move(current, old);
        try
        {
            File.Move(download, current);
        }
        catch
        {
            File.Move(old, current); // put the original back
            throw;
        }

        Process.Start(new ProcessStartInfo(current) { UseShellExecute = true });
    }

    /// <summary>Removes the previous version left behind by an update.</summary>
    public static void CleanUpOldVersion()
    {
        try
        {
            if (Environment.ProcessPath is { } p && File.Exists(p + ".old"))
                File.Delete(p + ".old");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Still locked right after the swap; it will be removed next time.
        }
    }
}
