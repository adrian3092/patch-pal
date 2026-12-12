namespace PatchPal.Core.Upgrading;

public sealed record UpgradeResult(
    string Name,
    string Id,
    string Source,
    bool Success,
    int? ExitCode,
    string Message,
    string Log)
{
    /// <summary>Why the attempt couldn't be recorded in History, or null when it was.</summary>
    public string? HistoryError { get; init; }

    /// <summary>
    /// The downloaded MSIX package Windows is holding until the app closes, or null. Such an
    /// update isn't a success yet: the old version is still the one installed.
    /// </summary>
    public MsixPackageName? WaitingPackage { get; init; }

    public bool IsWaiting => WaitingPackage is not null;
}
