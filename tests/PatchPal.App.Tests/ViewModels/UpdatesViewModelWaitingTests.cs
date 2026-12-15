using System.IO;
using PatchPal.App.ViewModels;
using PatchPal.Core.History;
using PatchPal.Core.Models;
using PatchPal.Core.Scanning;
using PatchPal.Core.Settings;
using PatchPal.Core.Sources;
using PatchPal.Core.Upgrading;
using ScanState = PatchPal.App.ScanState;

namespace PatchPal.App.Tests.ViewModels;

/// <summary>An MSIX update Windows holds until the app closes, and the button that finishes it.</summary>
public class UpdatesViewModelWaitingTests : IDisposable
{
    private const string Staged = "OpenAI.Codex_26.1111.2228.0_x64__2p2nqsd0c76g0";
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    public void Dispose() => _dir.Delete(recursive: true);

    private (UpdatesViewModel Vm, FakeMsix Msix, HistoryStore History) Setup(bool closeApps = false)
    {
        var msix = new FakeMsix();
        var sources = new IPackageSource[] { new MsixAppSource() };
        var history = new HistoryStore(_dir.FullName);
        var vm = new UpdatesViewModel(
            new ScanService(new FakePrograms(new InstalledProgram("ChatGPT", "26.1106.6628.0", "OpenAI")), sources),
            new BatchUpgradeRunner(new UpgradeRunner(sources, msix: msix), history),
            new ScanState(), new AppSettings { CloseAppsToFinishUpdates = closeApps });
        return (vm, msix, history);
    }

    private static async Task<UpdateRowViewModel> UpdateAsync(UpdatesViewModel vm)
    {
        await vm.ScanAsync();
        var row = Assert.Single(vm.Rows);
        await vm.UpdateOneAsync(row);
        return row;
    }

    [Fact]
    public async Task HeldUpdate_ShowsWaiting_WithTheFinishButton()
    {
        var (vm, _, _) = Setup();
        BatchSummary? summary = null;
        vm.BatchCompleted += s => summary = s;

        var row = await UpdateAsync(vm);

        Assert.Equal(RowState.Waiting, row.State);
        Assert.Contains("waiting for ChatGPT to close", row.StateMessage);
        Assert.True(row.CanFinish);
        Assert.False(row.CanUpdate);
        Assert.Equal(new BatchSummary(0, 0, null, 1), summary);
    }

    [Fact]
    public async Task UpdateThatCouldNotBeChecked_SaysWhatToDoIfTheVersionStays()
    {
        var (vm, msix, _) = Setup();
        msix.FindError = new UnauthorizedAccessException("denied");

        var row = await UpdateAsync(vm);

        Assert.Equal(RowState.Succeeded, row.State);
        Assert.Contains("close ChatGPT", row.StateMessage);
    }

    [Fact]
    public async Task Rescan_KeepsTheWaitingRow()
    {
        // The page rescans after a batch, and the held update is still listed: the button must stay.
        var (vm, _, _) = Setup();
        await UpdateAsync(vm);

        await vm.ScanAsync();

        var row = Assert.Single(vm.Rows);
        Assert.Equal(RowState.Waiting, row.State);
        Assert.Equal(Staged, row.WaitingPackage?.FullName);
        Assert.True(row.CanFinish);
    }

    [Fact]
    public async Task Finish_ClosesTheAppAndInstalls_AfterTheUserAgrees()
    {
        var (vm, msix, history) = Setup();
        string? prompt = null;
        vm.ConfirmCloseInteraction = p => { prompt = p; return Task.FromResult(true); };
        var row = await UpdateAsync(vm);

        await vm.FinishOneAsync(row);

        Assert.Contains("close ChatGPT", prompt);
        Assert.Contains("Unsaved work", prompt);
        Assert.Equal([Staged], msix.Finished);
        Assert.Equal(RowState.Succeeded, row.State);
        Assert.False(row.CanFinish);
        Assert.False(vm.IsUpdating);
        Assert.True(history.Load()[^1].Success);
    }

    [Fact]
    public async Task Finish_Declined_ClosesNothing()
    {
        var (vm, msix, _) = Setup();
        vm.ConfirmCloseInteraction = _ => Task.FromResult(false);
        var row = await UpdateAsync(vm);

        await vm.FinishOneAsync(row);

        Assert.Empty(msix.Finished);
        Assert.Equal(RowState.Waiting, row.State);
    }

    [Fact]
    public async Task Finish_WindowsRefuses_ShowsWhy()
    {
        var (vm, msix, _) = Setup();
        msix.Result = new MsixFinishResult(false, "Windows couldn't finish the update (0x80073CF3): dependency");
        var row = await UpdateAsync(vm);

        await vm.FinishOneAsync(row);

        Assert.Equal(RowState.Failed, row.State);
        Assert.Contains("0x80073CF3", row.StateMessage);
        Assert.True(row.CanUpdate);                              // it can be tried again
    }

    [Fact]
    public async Task Finish_OnARowThatIsNotWaiting_DoesNothing()
    {
        var (vm, msix, _) = Setup();
        await vm.ScanAsync();

        await vm.FinishOneAsync(Assert.Single(vm.Rows));

        Assert.Empty(msix.Finished);
    }

    [Fact]
    public async Task CloseAppsOn_FinishesInTheSameBatch_WithoutAsking()
    {
        var (vm, msix, history) = Setup(closeApps: true);
        var asked = false;
        vm.ConfirmCloseInteraction = _ => { asked = true; return Task.FromResult(true); };
        BatchSummary? summary = null;
        vm.BatchCompleted += s => summary = s;

        var row = await UpdateAsync(vm);

        Assert.False(asked);
        Assert.Equal([Staged], msix.Finished);
        Assert.Equal(RowState.Succeeded, row.State);
        Assert.Equal(new BatchSummary(1, 0, null, 0), summary);
        var entry = Assert.Single(history.Load());
        Assert.True(entry.Success);
        Assert.Contains("Restart the application", entry.Log);     // winget's own output is kept
    }

    [Fact]
    public async Task CloseAppsOn_WindowsRefuses_IsAFailure()
    {
        var (vm, msix, _) = Setup(closeApps: true);
        msix.Result = new MsixFinishResult(false, "Windows couldn't finish the update (0x80073CF3): dependency");

        var row = await UpdateAsync(vm);

        Assert.Equal(RowState.Failed, row.State);
        Assert.Contains("0x80073CF3", row.StateMessage);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task UpdateAllPrompt_MentionsClosingApps_OnlyWhenOn(bool closeApps, bool mentioned)
    {
        var (vm, _, _) = Setup(closeApps);
        string? prompt = null;
        vm.ConfirmInteraction = p => { prompt = p; return Task.FromResult(false); };
        await vm.ScanAsync();

        await vm.UpdateAllCommand.ExecuteAsync(null);

        Assert.Equal(mentioned, prompt?.Contains("may be closed") == true);
    }

    [Fact]
    public async Task ScanWhileFinishing_PutsTheResultOnTheRowNowShowing()
    {
        // A scan rebuilds the list; the finish result must not land on a row that's gone.
        var (vm, msix, _) = Setup();
        var row = await UpdateAsync(vm);
        msix.WhileFinishing = vm.ScanAsync;

        await vm.FinishOneAsync(row);

        var shown = Assert.Single(vm.Rows);
        Assert.NotSame(row, shown);
        Assert.Equal(RowState.Succeeded, shown.State);
        Assert.False(vm.IsUpdating);
    }

    /// <summary>winget offering ChatGPT, an MSIX app, and reporting success for its update.</summary>
    private sealed class MsixAppSource : IPackageSource, IInstalledMsixLookup
    {
        public string Name => "winget";
        public string ExecutableName => "winget";
        public bool IsInstalled() => true;

        public Task<IReadOnlyList<UpgradeCandidate>> ListOutdatedAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<UpgradeCandidate>>(
                [new UpgradeCandidate("ChatGPT", "OpenAI.ChatGPT", "26.1106.6628.0", "26.1111.2228.0", "winget", "winget")]);

        public Task<ProcessResult> RunUpgradeAsync(string packageId, string? repository = null, CancellationToken ct = default)
            => Task.FromResult(new ProcessResult(0, "Successfully installed. Restart the application to complete the upgrade.", ""));

        public Task<MsixPackageName?> InstalledMsixAsync(string packageId, CancellationToken ct = default)
            => Task.FromResult(MsixPackageName.TryParse("OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0"));
    }

    private sealed class FakeMsix : IMsixDeployer
    {
        public MsixFinishResult Result { get; set; } = new(true, "Succeeded.");
        public List<string> Finished { get; } = [];
        public Exception? FindError { get; set; }
        public MsixPackageName? FindStagedUpdate(MsixPackageName installed)
            => FindError is null ? MsixPackageName.NewestUpdate(installed, [Staged]) : throw FindError;

        /// <summary>Runs while the app is being closed, to stand in for something happening meanwhile.</summary>
        public Func<Task>? WhileFinishing { get; set; }

        public async Task<MsixFinishResult> FinishClosingAppAsync(MsixPackageName package, CancellationToken ct = default)
        {
            Finished.Add(package.FullName);
            if (WhileFinishing is not null) await WhileFinishing();
            return Result;
        }
    }
}
