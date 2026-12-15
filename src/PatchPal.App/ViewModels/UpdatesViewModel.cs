using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PatchPal.Core.Scanning;
using PatchPal.Core.Settings;
using PatchPal.Core.Upgrading;

namespace PatchPal.App.ViewModels;

/// <summary>How a batch went: updates that worked, ones that failed, ones Windows holds until the app closes, and why History missed any.</summary>
public sealed record BatchSummary(int Succeeded, int Failed, string? HistoryError, int Waiting = 0);

/// <summary>
/// Drives the Updates page: scan, filter, select, and run upgrades with in-place
/// row progress. Constructed with explicit dependencies for testability; the page
/// uses the parameterless overload that pulls from AppServices.
/// </summary>
public sealed partial class UpdatesViewModel : ObservableObject
{
    private readonly ScanService _scanService;
    private readonly BatchUpgradeRunner _batchRunner;
    private readonly ScanState _scanState;
    private readonly Func<AppSettings> _settings;
    private readonly TimeProvider _clock;
    private CancellationTokenSource? _scanCts;
    private DateTimeOffset _scanStartedAt;

    // A double-click's second press lands on the Scan button after it has turned into Cancel.
    private static readonly TimeSpan DoubleClickGrace = TimeSpan.FromMilliseconds(500);

    /// <summary>Asks the user to confirm a batch; the page wires a dialog, tests stub it.</summary>
    public Func<string, Task<bool>> ConfirmInteraction { get; set; } = _ => Task.FromResult(true);

    /// <summary>Asks the user before closing an app to finish its update; the page wires a dialog, tests stub it.</summary>
    public Func<string, Task<bool>> ConfirmCloseInteraction { get; set; } = _ => Task.FromResult(true);

    /// <summary>Asks before Patch Pal closes to update itself.</summary>
    public Func<string, Task<bool>> ConfirmSelfUpdateInteraction { get; set; } = _ => Task.FromResult(true);

    /// <summary>Starts Patch Pal's own update and closes the app. Tests replace it.</summary>
    public Action StartSelfUpdateInteraction { get; set; } = () =>
    {
        SelfUpdate.Start(Environment.ProcessPath ?? "");
        System.Windows.Application.Current?.Shutdown();
    };

    /// <summary>Fires after a batch finishes so the page can show a snackbar summary.</summary>
    public event Action<BatchSummary>? BatchCompleted;

    public ObservableCollection<UpdateRowViewModel> Rows { get; } = [];
    public ObservableCollection<string> Warnings { get; } = [];

    [ObservableProperty]
    private string _filterText = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanActOnRows))]
    [NotifyCanExecuteChangedFor(nameof(UpdateAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(UpdateSelectedCommand))]
    private bool _isScanning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanActOnRows))]
    [NotifyCanExecuteChangedFor(nameof(UpdateAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(UpdateSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    private bool _isUpdating;

    /// <summary>
    /// Row buttons and batch commands are on: neither a scan nor a batch is running. A scan rebuilds
    /// the list a batch is working through, so the two never overlap.
    /// </summary>
    public bool CanActOnRows => !IsScanning && !IsUpdating;

    [ObservableProperty]
    private string _lastScanText = "Not scanned yet";

    [ObservableProperty]
    private int _updateCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UpdateAllLabel))]
    [NotifyCanExecuteChangedFor(nameof(UpdateAllCommand))]
    private int _updatableCount;                                  // excludes apps that update themselves

    public string UpdateAllLabel => $"Update all ({UpdatableCount})";

    /// <summary>Whether a scan has finished, here or on another page sharing the results.</summary>
    public bool HasScanned => _scanState.LastResult is not null;

    /// <summary>
    /// Text for an empty list; never claims "up to date" before a scan or while a source failed to answer.
    /// </summary>
    public string EmptyStateText =>
        !HasScanned ? "No scan yet. Click Scan to check for updates."
        : Warnings.Count > 0 ? "No updates found"
        : "Everything is up to date";

    public UpdatesViewModel() : this(
        AppServices.ScanService, AppServices.BatchUpgradeRunner, AppServices.ScanState, () => AppServices.Settings)
    {
    }

    public UpdatesViewModel(ScanService scanService, BatchUpgradeRunner batchRunner, ScanState scanState, AppSettings settings)
        : this(scanService, batchRunner, scanState, () => settings)
    {
    }

    /// <param name="settings">Read as each scan starts: the page stays alive while the Settings page changes them.</param>
    public UpdatesViewModel(
        ScanService scanService, BatchUpgradeRunner batchRunner, ScanState scanState, Func<AppSettings> settings,
        TimeProvider? clock = null)
    {
        _scanService = scanService;
        _batchRunner = batchRunner;
        _scanState = scanState;
        _settings = settings;
        _clock = clock ?? TimeProvider.System;
    }

    // Concurrent: while a scan runs the button reads "Cancel", and pressing it re-enters here to cancel.
    // Off during a batch; the batch rescans by itself when it ends.
    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(CanScan))]
    public async Task ScanAsync()
    {
        if (IsScanning)                                            // Scan button doubles as Cancel
        {
            if (_clock.GetUtcNow() - _scanStartedAt >= DoubleClickGrace) _scanCts?.Cancel();
            return;
        }

        IsScanning = true;
        _scanState.IsScanning = true;
        _scanCts = new CancellationTokenSource();
        _scanStartedAt = _clock.GetUtcNow();
        try
        {
            var options = ScanOptions.FromSettings(_settings());
            var result = await Task.Run(() => _scanService.ScanAsync(options, _scanCts.Token), _scanCts.Token);

            var now = _clock.GetLocalNow();
            _scanState.LastResult = result;
            _scanState.LastScanTime = now;

            // The page rescans right after a batch. An update that failed, or that Windows is holding
            // until the app closes, and is still offered at the same version keeps that state, so the
            // reason (and the way to finish) stays on screen.
            var kept = Rows.Where(r => r.State is RowState.Failed or RowState.Waiting)
                .GroupBy(OutcomeKey).ToDictionary(g => g.Key, g => g.First());
            Rows.Clear();
            foreach (var row in result.Rows.Where(r => r.IsUpdate))
            {
                var vm = new UpdateRowViewModel(row);
                if (kept.TryGetValue(OutcomeKey(vm), out var before))
                {
                    vm.State = before.State;
                    vm.StateMessage = before.StateMessage;
                    vm.Log = before.Log;
                    vm.WaitingPackage = before.WaitingPackage;
                }
                Rows.Add(vm);
            }
            UpdateCount = Rows.Count;
            UpdatableCount = Rows.Count(r => r.IsUpdatable);

            Warnings.Clear();
            foreach (var w in result.Warnings) Warnings.Add(w);
            if (options.AllSourcesOff)
                Warnings.Add("Every package source is switched off in Settings, so updates aren't checked.");
            else if (result.EnabledSources.Count == 0)
                Warnings.Add("No package manager detected (winget, Scoop, Chocolatey), so updates cannot be checked.");
            OnPropertyChanged(nameof(HasScanned));
            OnPropertyChanged(nameof(EmptyStateText));

            LastScanText = $"Last scanned {LocalFormat.Time(now)}";
        }
        catch (OperationCanceledException)
        {
            // The previous results stay on screen, so keep their time.
            LastScanText = _scanState.LastScanTime is { } last
                ? $"Scan cancelled · last scanned {LocalFormat.Time(last)}"
                : "Scan cancelled";
        }
        finally
        {
            IsScanning = false;
            _scanState.IsScanning = false;
            _scanCts = null;
        }
    }

    private static string OutcomeKey(UpdateRowViewModel row) => $"{row.Source}|{row.Row.PackageId}|{row.Available}";

    // The row's one-line result. A success Patch Pal couldn't confirm says what to do if it didn't take.
    private static string Outcome(UpgradeResult result)
        => !result.Success ? result.Message
            : result.MayBeHeld ? $"Updated. If the version doesn't change, close {result.Name}."
            : "Updated";

    private UpdateRowViewModel CurrentRow(UpdateRowViewModel row)
        => Rows.Contains(row) ? row : Rows.FirstOrDefault(r => OutcomeKey(r) == OutcomeKey(row)) ?? row;

    /// <summary>Filter predicate shared by the page's CollectionView and the tests.</summary>
    public bool MatchesFilter(UpdateRowViewModel row, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter)) return true;
        return row.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || row.Row.PackageId.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || row.Source.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    [RelayCommand(CanExecute = nameof(CanUpdateAll))]
    public Task UpdateAllAsync()
        => RunBatchAsync(Rows.Where(r => r.CanUpdate).ToList(), $"Update all {UpdatableCount} packages?");

    private bool CanUpdateAll() => UpdatableCount > 0 && CanActOnRows;

    private bool CanScan() => !IsUpdating;

    [RelayCommand(CanExecute = nameof(CanActOnRows))]
    public Task UpdateSelectedAsync()
    {
        var selected = Rows.Where(r => r.IsSelected && r.CanUpdate).ToList();
        return selected.Count == 0
            ? Task.CompletedTask
            : RunBatchAsync(selected, $"Update {selected.Count} selected package(s)?");
    }

    [RelayCommand]
    public Task UpdateOneAsync(UpdateRowViewModel row)
        => row.CanUpdate ? RunBatchAsync([row], null) : Task.CompletedTask;

    /// <summary>
    /// Updates Patch Pal itself: its installer has to close the app, so the update runs on its own
    /// after Patch Pal exits, and Patch Pal opens again when it's done.
    /// </summary>
    [RelayCommand]
    public async Task UpdateSelfAsync(UpdateRowViewModel row)
    {
        if (!row.CanSelfUpdate || !CanActOnRows) return;
        if (!await ConfirmSelfUpdateInteraction(
                $"Patch Pal will close, install version {row.Available}, and open again. Continue?")) return;
        if (!CanActOnRows) return;   // a scan started while the question was open
        try
        {
            StartSelfUpdateInteraction();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            row.State = RowState.Failed;
            row.StateMessage = $"Couldn't start the update: {ex.Message}";
        }
    }

    /// <summary>
    /// Closes the app and installs the update Windows was holding for it, once the user agrees:
    /// closing the app loses any unsaved work in it.
    /// </summary>
    [RelayCommand]
    public async Task FinishOneAsync(UpdateRowViewModel row)
    {
        if (!row.CanFinish || row.WaitingPackage is not { } package || IsUpdating || IsScanning) return;
        if (!await ConfirmCloseInteraction(
                $"Patch Pal will close {row.Name}, including anything it runs in the background, to finish " +
                "its update. Unsaved work in it will be lost. Continue?")) return;

        IsUpdating = true;
        row.State = RowState.Updating;
        row.StateMessage = "Finishing…";
        try
        {
            var item = new BatchItem(row.Source, row.Row.PackageId, row.Name, row.Current, row.Available, row.Row.Repository);
            var result = await _batchRunner.FinishWaitingAsync(item, package);
            // A scan started meanwhile rebuilds the list; the result goes on the row now showing.
            row = CurrentRow(row);
            row.State = result.Success ? RowState.Succeeded : RowState.Failed;
            row.StateMessage = Outcome(result);
            row.Log = result.Log;
            row.WaitingPackage = null;
            BatchCompleted?.Invoke(new BatchSummary(result.Success ? 1 : 0, result.Success ? 0 : 1, result.HistoryError));
        }
        finally
        {
            if (row.State == RowState.Updating)
            {
                row.State = RowState.Failed;
                row.StateMessage = "Stopped before this update reported back.";
            }
            IsUpdating = false;
        }
    }

    private async Task RunBatchAsync(IReadOnlyList<UpdateRowViewModel> rows, string? confirmPrompt)
    {
        if (rows.Count == 0 || !CanActOnRows) return;
        var closeApps = _settings().CloseAppsToFinishUpdates;
        if (confirmPrompt is not null && closeApps)
            confirmPrompt += " Store apps that are running, such as ChatGPT, may be closed to finish their updates.";
        if (confirmPrompt is not null && !await ConfirmInteraction(confirmPrompt)) return;

        IsUpdating = true;
        var byKey = rows.ToDictionary(r => $"{r.Source}|{r.Row.PackageId}");
        var items = rows.Select(r => new BatchItem(r.Source, r.Row.PackageId, r.Name, r.Current, r.Available, r.Row.Repository)).ToList();

        void OnUi(Action action)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.CheckAccess())
                action();
            else
                dispatcher.Invoke(action);
        }

        try
        {
            var results = await _batchRunner.RunAsync(items,
                onItemStarted: item => OnUi(() =>
                {
                    var row = byKey[$"{item.Source}|{item.PackageId}"];
                    row.State = RowState.Updating;
                    row.StateMessage = "Updating…";
                }),
                onItemFinished: (item, result) => OnUi(() =>
                {
                    var row = byKey[$"{item.Source}|{item.PackageId}"];
                    row.State = result.IsWaiting ? RowState.Waiting
                        : result.Success ? RowState.Succeeded : RowState.Failed;
                    row.StateMessage = Outcome(result);
                    row.Log = result.Log;
                    row.WaitingPackage = result.WaitingPackage;
                }),
                closeWaitingApps: closeApps);

            var ok = results.Count(r => r.Success);
            var waiting = results.Count(r => r.IsWaiting);
            var historyError = results.Select(r => r.HistoryError).FirstOrDefault(e => e is not null);
            BatchCompleted?.Invoke(new BatchSummary(ok, results.Count - ok - waiting, historyError, waiting));
        }
        finally
        {
            // A row still spinning never got its result: the batch ended before that update reported back.
            foreach (var row in rows.Where(r => r.State == RowState.Updating))
            {
                row.State = RowState.Failed;
                row.StateMessage = "Stopped before this update reported back.";
            }
            IsUpdating = false;
        }
    }
}
