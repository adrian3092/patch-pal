using PatchPal.Core.Upgrading;

namespace PatchPal.Core.Tests.Upgrading;

/// <summary>Windows may install the package but never reply; the wait must still end.</summary>
public class MsixFinishWaiterTests
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(10);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    // Stands in for the Surface: the install never reports back.
    private static Task<MsixFinishResult> NeverReplies(CancellationToken ct)
        => Task.Delay(Timeout.Infinite, ct).ContinueWith(_ => new MsixFinishResult(true, "never"), ct);

    [Fact]
    public async Task Reply_IsTheResult()
    {
        var failed = new MsixFinishResult(false, "Windows couldn't finish the update (0x80073CF3): dependency");
        var result = await MsixFinishWaiter.WaitAsync(_ => Task.FromResult(failed), () => false, Poll, Limit);
        Assert.Same(failed, result);
    }

    [Fact]
    public async Task InstallChecks_DoNotRunOnTheCallersThread()
    {
        // The caller is usually the UI thread, and asking Windows about packages can take a moment.
        var callers = new MarkingContext();
        bool? onCaller = null;
        Task<MsixFinishResult> waiting;
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(callers);
        try
        {
            waiting = MsixFinishWaiter.WaitAsync(NeverReplies,
                () => { onCaller ??= SynchronizationContext.Current == callers; return true; }, Poll, Limit);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        Assert.True((await waiting).Success);
        Assert.False(onCaller);
    }

    // Runs posted work with itself as the current context, like a UI thread's dispatcher.
    private sealed class MarkingContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
            => ThreadPool.QueueUserWorkItem(_ =>
            {
                SetSynchronizationContext(this);
                d(state);
            });
    }

    [Fact]
    public async Task NoReply_ButInstalled_IsSuccess()
    {
        var checks = 0;
        var result = await MsixFinishWaiter.WaitAsync(NeverReplies, () => ++checks >= 3, Poll, Limit);
        Assert.True(result.Success);
        Assert.Equal(3, checks);
    }

    [Fact]
    public async Task NoReply_NotInstalled_FailsAtTheTimeLimit()
    {
        var limit = TimeSpan.FromMilliseconds(200);
        var result = await MsixFinishWaiter.WaitAsync(NeverReplies, () => false, Poll, limit);
        Assert.False(result.Success);
        Assert.Equal(MsixFinishWaiter.TimedOutMessage(limit), result.Message);
    }

    [Fact]
    public async Task InstalledJustAsTheTimeLimitHits_IsSuccess()
    {
        // The last check happens after the limit, so a late install still counts. The poll is far
        // longer than the limit, so that last check is the only one. "Installed" turns true at half
        // the limit: a timer can fire a few milliseconds early, so the full limit would be flaky.
        var limit = TimeSpan.FromMilliseconds(100);
        var started = DateTime.UtcNow;
        var result = await MsixFinishWaiter.WaitAsync(
            NeverReplies, () => DateTime.UtcNow - started >= limit / 2, TimeSpan.FromSeconds(10), limit);
        Assert.True(result.Success);
    }

    [Fact]
    public async Task UserCancel_IsNotSwallowed()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => MsixFinishWaiter.WaitAsync(NeverReplies, () => false, Poll, Limit, cts.Token));
    }

    [Fact]
    public void TimedOutMessage_SaysWhatToDo()
        => Assert.Equal(
            "Windows didn't finish the update within 5 minutes. Close the app and run the update again.",
            MsixFinishWaiter.TimedOutMessage(TimeSpan.FromMinutes(5)));
}
