using CommunityToolkit.Mvvm.ComponentModel;
using PatchPal.Core.Models;
using PatchPal.Core.Upgrading;

namespace PatchPal.App.ViewModels;

/// <summary>One row on the Updates / All apps pages: a ReportRow plus UI state.</summary>
public sealed partial class UpdateRowViewModel(ReportRow row) : ObservableObject
{
    public ReportRow Row { get; } = row;

    public string Name => Row.Name;
    public string? Publisher => Row.Publisher;
    public string Current => Row.Current;
    public string Available => Row.Available;
    public string Source => Row.PackageSource;
    public string Status => Row.Status;
    public bool IsUpdate => Row.IsUpdate;

    /// <summary>An update the app installs itself because its package manager can't (Microsoft Edge).</summary>
    public bool UpdatesItself => IsUpdate && SelfUpdatingApps.IsSelfUpdating(Source, Row.PackageId);

    /// <summary>Patch Pal's own update. Its installer closes Patch Pal, so it never runs in a batch.</summary>
    public bool IsPatchPal => IsUpdate && SelfUpdate.IsPatchPal(Source, Row.PackageId);

    /// <summary>An update Patch Pal can apply through the row's package manager, alone or in a batch.</summary>
    public bool IsUpdatable => IsUpdate && !UpdatesItself && !IsPatchPal;

    /// <summary>Hover text for a failed row: the whole message, which may be trimmed on screen, then the log.</summary>
    public string FailureDetails => string.IsNullOrWhiteSpace(Log) ? StateMessage : $"{StateMessage}\n\n{Log}";

    /// <summary>Status as shown on the All apps page: an app that updates itself says so.</summary>
    public string DisplayStatus => UpdatesItself ? "Updates itself" : Status;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUpdate))]
    [NotifyPropertyChangedFor(nameof(CanFinish))]
    [NotifyPropertyChangedFor(nameof(CanSelfUpdate))]
    private RowState _state = RowState.Idle;

    /// <summary>The downloaded package Windows is holding until the app closes, while <see cref="State"/> is Waiting.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFinish))]
    private MsixPackageName? _waitingPackage;

    /// <summary>"Close app and finish" shown: the update is downloaded and only needs the app closed.</summary>
    public bool CanFinish => State == RowState.Waiting && WaitingPackage is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FailureDetails))]
    private string _stateMessage = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FailureDetails))]
    private string _log = "";

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Per-row Update button enabled: only for updatable rows not already running.</summary>
    public bool CanUpdate => IsUpdatable && State is RowState.Idle or RowState.Failed;

    /// <summary>"Update and restart" shown, on Patch Pal's own row.</summary>
    public bool CanSelfUpdate => IsPatchPal && State is RowState.Idle or RowState.Failed;
}
