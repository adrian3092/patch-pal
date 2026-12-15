using PatchPal.Core.History;

namespace PatchPal.Core.Upgrading;

/// <summary>One queued upgrade: where it goes and what versions it moves between.</summary>
public sealed record BatchItem(
    string Source, string PackageId, string Name, string FromVersion, string ToVersion, string? Repository = null);

/// <summary>
/// Runs a batch of upgrades: sequential within each source (a package manager cannot
/// run concurrently with itself), parallel across sources. Every attempt, success or
/// failure, is appended to History, and a failure never blocks the rest of the batch,
/// not even a failure to write History: that result carries the reason instead.
/// Callbacks may fire on worker threads; UI callers must marshal to the dispatcher.
/// With <c>closeWaitingApps</c>, an update Windows holds until its app closes is finished at once
/// by closing the app, and History gets the outcome of the whole attempt.
/// </summary>
public sealed class BatchUpgradeRunner(UpgradeRunner runner, HistoryStore history)
{
    public async Task<IReadOnlyList<UpgradeResult>> RunAsync(
        IReadOnlyList<BatchItem> items,
        Action<BatchItem>? onItemStarted = null,
        Action<BatchItem, UpgradeResult>? onItemFinished = null,
        CancellationToken ct = default,
        bool closeWaitingApps = false)
    {
        var results = new List<UpgradeResult>();
        var gate = new object();

        await Task.WhenAll(items.GroupBy(i => i.Source).Select(async group =>
        {
            foreach (var item in group)
            {
                ct.ThrowIfCancellationRequested();
                onItemStarted?.Invoke(item);
                var result = await runner.UpgradeAsync(item.Source, item.PackageId, item.Name, item.Repository, ct);
                if (closeWaitingApps && result.WaitingPackage is { } package)
                    result = Combine(result, await runner.FinishWaitingAsync(
                        item.Source, item.PackageId, item.Name, package, ct));
                result = Record(item, result);
                lock (gate) results.Add(result);
                onItemFinished?.Invoke(item, result);
            }
        }));

        return results;
    }

    /// <summary>Closes the app and installs the update Windows was holding for it, and records that in History.</summary>
    public async Task<UpgradeResult> FinishWaitingAsync(BatchItem item, MsixPackageName package, CancellationToken ct = default)
        => Record(item, await runner.FinishWaitingAsync(item.Source, item.PackageId, item.Name, package, ct));

    // The finish decides the outcome; the log keeps what winget said before it.
    private static UpgradeResult Combine(UpgradeResult upgrade, UpgradeResult finish)
        => finish with
        {
            ExitCode = upgrade.ExitCode,
            Log = string.Join("\n\n", new[] { upgrade.Log, finish.Log }.Where(s => !string.IsNullOrWhiteSpace(s))),
        };

    // The upgrade has already run by now, so failing to log it must not stop the batch.
    private UpgradeResult Record(BatchItem item, UpgradeResult result)
    {
        try
        {
            history.Append(new HistoryEntry(
                DateTimeOffset.Now, item.Name, item.PackageId, item.Source,
                item.FromVersion, item.ToVersion, result.Success, result.Message, result.Log)
            {
                Waiting = result.IsWaiting,
                MayBeHeld = result.MayBeHeld,
            });
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return result with { HistoryError = ex.Message };
        }
    }
}
