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

/// <summary>A scan and a batch never overlap, and the page shows it instead of ignoring clicks.</summary>
public class UpdatesViewModelBusyTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    public void Dispose() => _dir.Delete(recursive: true);

    private (UpdatesViewModel Vm, GatedSource Source) Setup()
    {
        var source = new GatedSource();
        var sources = new IPackageSource[] { source };
        var vm = new UpdatesViewModel(
            new ScanService(new FakePrograms(new InstalledProgram("Git", "2.46.0", "Git")), sources),
            new BatchUpgradeRunner(new UpgradeRunner(sources), new HistoryStore(_dir.FullName)),
            new ScanState(), new AppSettings());
        vm.ConfirmInteraction = _ => Task.FromResult(true);
        return (vm, source);
    }

    [Fact]
    public async Task DuringABatch_ScanAndRowButtonsAreOff()
    {
        var (vm, source) = Setup();
        await vm.ScanAsync();
        source.HoldUpgrades();

        var batch = vm.UpdateAllAsync();

        Assert.False(vm.ScanCommand.CanExecute(null));
        Assert.False(vm.UpdateAllCommand.CanExecute(null));
        Assert.False(vm.UpdateSelectedCommand.CanExecute(null));
        Assert.False(vm.CanActOnRows);

        source.Release();
        await batch;
        while (vm.IsScanning) await Task.Delay(10);   // the rescan after a batch

        Assert.True(vm.ScanCommand.CanExecute(null));
        Assert.True(vm.CanActOnRows);
    }

    [Fact]
    public async Task DuringAScan_UpdatesDoNotStart()
    {
        var (vm, source) = Setup();
        await vm.ScanAsync();
        var row = Assert.Single(vm.Rows);
        source.HoldScans();

        var scan = vm.ScanAsync();
        Assert.False(vm.CanActOnRows);
        Assert.False(vm.UpdateAllCommand.CanExecute(null));
        await vm.UpdateOneAsync(row);

        source.Release();
        await scan;
        Assert.Empty(source.Upgraded);
    }

    private sealed class GatedSource : IPackageSource
    {
        private TaskCompletionSource? _scanGate;
        private TaskCompletionSource? _upgradeGate;

        public List<string> Upgraded { get; } = [];
        public string Name => "winget";
        public string ExecutableName => "winget";
        public bool IsInstalled() => true;

        public void HoldScans() => _scanGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        public void HoldUpgrades() => _upgradeGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release()
        {
            _scanGate?.TrySetResult();
            _upgradeGate?.TrySetResult();
            _scanGate = _upgradeGate = null;
        }

        public async Task<IReadOnlyList<UpgradeCandidate>> ListOutdatedAsync(CancellationToken ct = default)
        {
            if (_scanGate is { } gate) await gate.Task;
            return [new UpgradeCandidate("Git", "Git.Git", "2.46.0", "2.47.0", "winget", "winget")];
        }

        public async Task<ProcessResult> RunUpgradeAsync(string packageId, string? repository = null, CancellationToken ct = default)
        {
            if (_upgradeGate is { } gate) await gate.Task;
            Upgraded.Add(packageId);
            return new ProcessResult(0, "", "");
        }
    }
}
