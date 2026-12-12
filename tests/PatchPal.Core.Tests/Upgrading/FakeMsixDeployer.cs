using PatchPal.Core.Upgrading;

namespace PatchPal.Core.Tests.Upgrading;

public sealed class FakeMsixDeployer : IMsixDeployer
{
    /// <summary>Full names of the packages unpacked on the fake PC.</summary>
    public HashSet<string> Staged { get; } = [];

    public MsixFinishResult FinishResult { get; set; } = new(true, "Succeeded.");

    public List<string> Finished { get; } = [];

    public MsixPackageName? FindStagedUpdate(MsixPackageName installed)
        => MsixPackageName.NewestUpdate(installed, Staged);

    public Task<MsixFinishResult> FinishClosingAppAsync(MsixPackageName package, CancellationToken ct = default)
    {
        Finished.Add(package.FullName);
        return Task.FromResult(FinishResult);
    }
}
