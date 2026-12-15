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

/// <summary>Patch Pal listed as an update to itself: never in a batch, updated on its own and reopened.</summary>
public class UpdatesViewModelSelfUpdateTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    public void Dispose() => _dir.Delete(recursive: true);

    private (UpdatesViewModel Vm, WingetFake Winget, List<string> Prompts, List<string> Started) Setup()
    {
        var winget = new WingetFake();
        var sources = new IPackageSource[] { winget };
        var vm = new UpdatesViewModel(
            new ScanService(new FakePrograms(
                new InstalledProgram("Patch Pal", "2.3.0", "Patch Pal contributors"),
                new InstalledProgram("Git", "2.46.0", "The Git Development Community")), sources),
            new BatchUpgradeRunner(new UpgradeRunner(sources), new HistoryStore(_dir.FullName)),
            new ScanState(), new AppSettings());
        var prompts = new List<string>();
        var started = new List<string>();
        vm.ConfirmInteraction = p => { prompts.Add(p); return Task.FromResult(true); };
        vm.ConfirmSelfUpdateInteraction = p => { prompts.Add(p); return Task.FromResult(true); };
        vm.StartSelfUpdateInteraction = () => started.Add("self");
        return (vm, winget, prompts, started);
    }

    private static UpdateRowViewModel PatchPalRow(UpdatesViewModel vm) => vm.Rows.Single(r => r.Name == "Patch Pal");

    [Fact]
    public async Task UpdateAll_LeavesPatchPalOut()
    {
        var (vm, winget, _, _) = Setup();
        await vm.ScanAsync();

        Assert.Equal(1, vm.UpdatableCount);
        await vm.UpdateAllAsync();

        Assert.Equal(["Git.Git"], winget.Upgraded);
        Assert.Equal(RowState.Idle, PatchPalRow(vm).State);
    }

    [Fact]
    public async Task UpdateSelected_LeavesPatchPalOut()
    {
        var (vm, winget, _, _) = Setup();
        await vm.ScanAsync();
        foreach (var row in vm.Rows) row.IsSelected = true;

        await vm.UpdateSelectedAsync();

        Assert.Equal(["Git.Git"], winget.Upgraded);
    }

    [Fact]
    public async Task PatchPalsRow_OffersUpdateAndRestart_NotTheUsualButton()
    {
        var (vm, _, _, _) = Setup();
        await vm.ScanAsync();
        var row = PatchPalRow(vm);

        Assert.False(row.CanUpdate);
        Assert.True(row.CanSelfUpdate);
    }

    [Fact]
    public async Task UpdateSelf_AsksFirst_ThenStartsTheUpdate()
    {
        var (vm, winget, prompts, started) = Setup();
        await vm.ScanAsync();

        await vm.UpdateSelfAsync(PatchPalRow(vm));

        Assert.Contains("2.4.0", Assert.Single(prompts));
        Assert.Equal(["self"], started);
        Assert.Empty(winget.Upgraded);   // the batch runner is never used for it
    }

    [Fact]
    public async Task UpdateSelf_Declined_DoesNothing()
    {
        var (vm, _, _, started) = Setup();
        vm.ConfirmSelfUpdateInteraction = _ => Task.FromResult(false);
        await vm.ScanAsync();

        await vm.UpdateSelfAsync(PatchPalRow(vm));

        Assert.Empty(started);
    }

    [Fact]
    public async Task UpdateSelf_WhenAScanStartsDuringTheQuestion_DoesNotClosePatchPal()
    {
        var (vm, _, _, started) = Setup();
        await vm.ScanAsync();
        Task? scan = null;
        vm.ConfirmSelfUpdateInteraction = _ =>
        {
            scan = vm.ScanAsync();   // the launch scan, say, begins while the dialog is open
            return Task.FromResult(true);
        };

        await vm.UpdateSelfAsync(PatchPalRow(vm));
        await scan!;

        Assert.Empty(started);
    }

    [Fact]
    public async Task UpdateSelf_ThatCannotStart_ShowsWhy()
    {
        var (vm, _, _, _) = Setup();
        vm.StartSelfUpdateInteraction = () => throw new System.ComponentModel.Win32Exception(2, "The system cannot find the file specified.");
        await vm.ScanAsync();
        var row = PatchPalRow(vm);

        await vm.UpdateSelfAsync(row);

        Assert.Equal(RowState.Failed, row.State);
        Assert.Contains("cannot find the file", row.StateMessage);
    }

    private sealed class WingetFake : IPackageSource
    {
        public List<string> Upgraded { get; } = [];
        public string Name => "winget";
        public string ExecutableName => "winget";
        public bool IsInstalled() => true;

        public Task<IReadOnlyList<UpgradeCandidate>> ListOutdatedAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<UpgradeCandidate>>(
            [
                new UpgradeCandidate("Patch Pal", "adrian3092.PatchPal", "2.3.0", "2.4.0", "winget", "winget"),
                new UpgradeCandidate("Git", "Git.Git", "2.46.0", "2.47.0", "winget", "winget"),
            ]);

        public Task<ProcessResult> RunUpgradeAsync(string packageId, string? repository = null, CancellationToken ct = default)
        {
            Upgraded.Add(packageId);
            return Task.FromResult(new ProcessResult(0, "", ""));
        }
    }
}
