namespace PatchPal.Core.Upgrading;

/// <summary>
/// Waits for Windows to finish installing a held MSIX update without relying on its reply alone.
/// On a Surface (ARM64, elevated) Windows installed the package in a second but the reply never
/// reached the app, which then spun forever. So while waiting, this also checks whether the
/// package is installed, and gives up after a time limit, checking once more before it fails.
/// </summary>
public static class MsixFinishWaiter
{
    public static readonly TimeSpan DefaultPollInterval = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan DefaultTimeLimit = TimeSpan.FromMinutes(5);

    internal static readonly MsixFinishResult Installed = new(true, "Succeeded.");

    public static string TimedOutMessage(TimeSpan limit) =>
        $"Windows didn't finish the update within {limit.TotalMinutes:0} minutes. " +
        "Close the app and run the update again.";

    /// <param name="install">Asks Windows to install the package; its result decides when it arrives first.</param>
    /// <param name="isInstalled">Whether the package is installed for this user now. It must not throw.</param>
    public static async Task<MsixFinishResult> WaitAsync(
        Func<CancellationToken, Task<MsixFinishResult>> install,
        Func<bool> isInstalled,
        TimeSpan pollInterval,
        TimeSpan timeLimit,
        CancellationToken ct = default)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(timeLimit);
        // Off the caller's thread: the UI thread must never be the one Windows has to reply to.
        var installing = Task.Run(() => install(limit.Token), limit.Token);
        // The checks stay off the caller's thread too (ConfigureAwait(false)): asking Windows about
        // packages can take a moment, and the caller is usually the UI thread.
        try
        {
            while (!installing.IsCompleted)
            {
                await Task.WhenAny(installing, Task.Delay(pollInterval, limit.Token)).ConfigureAwait(false);
                if (installing.IsCompleted) break;
                limit.Token.ThrowIfCancellationRequested();
                if (isInstalled()) return Installed;
            }
            return await installing.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return isInstalled() ? Installed : new MsixFinishResult(false, TimedOutMessage(timeLimit));
        }
    }
}
