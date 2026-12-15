using System.Diagnostics;
using PatchPal.Core.Sources;

namespace PatchPal.Core.Upgrading;

/// <summary>
/// Patch Pal's own update. Its installer closes the running app, which would cut a batch short and
/// leave History without the result, so this update never runs in a batch. It runs on its own in a
/// hidden command window that outlives Patch Pal: winget installs the update, then Patch Pal opens again.
/// </summary>
public static class SelfUpdate
{
    public const string WingetId = "adrian3092.PatchPal";

    public static bool IsPatchPal(string source, string packageId)
        => string.Equals(source, "winget", StringComparison.OrdinalIgnoreCase)
           && string.Equals(packageId, WingetId, StringComparison.OrdinalIgnoreCase);

    /// <summary>The hidden command that updates Patch Pal and then opens <paramref name="restartPath"/>.</summary>
    public static ProcessStartInfo StartInfo(string restartPath)
    {
        var upgrade = $"winget upgrade --id {WingetId} --exact --source winget " +
                      "--accept-package-agreements --accept-source-agreements --disable-interactivity -h";
        // cmd expands % even inside quotes, and a quote would end the path early: such a path isn't reopened.
        var reopen = CanQuote(restartPath) ? $" & start \"\" \"{restartPath}\"" : "";
        // /s: cmd always drops the outer quotes. cmd looks for winget in its own folder before PATH,
        // so that folder is System32, not wherever Patch Pal was started from.
        return new ProcessStartInfo(WindowsTools.CmdPath, $"/d /s /c \"{upgrade}{reopen}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Environment.SystemDirectory,
        };
    }

    /// <summary>Starts the update. The caller exits right after, so the installer finds Patch Pal closed.</summary>
    public static void Start(string restartPath)
    {
        using var _ = Process.Start(StartInfo(restartPath));
    }

    private static bool CanQuote(string path)
        => path.Length > 0 && path.IndexOfAny(['"', '%']) < 0 && Path.IsPathFullyQualified(path);
}
