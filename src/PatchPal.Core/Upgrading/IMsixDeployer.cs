namespace PatchPal.Core.Upgrading;

/// <summary>What finishing a waiting MSIX update came to.</summary>
public sealed record MsixFinishResult(bool Success, string Message);

/// <summary>
/// The Windows package manager, for MSIX updates that winget downloaded but Windows put on hold
/// because the app was running.
/// </summary>
public interface IMsixDeployer
{
    /// <summary>
    /// The newest later version of <paramref name="installed"/> that is downloaded and unpacked on
    /// this PC, waiting to be installed; null when there is none.
    /// </summary>
    /// <exception cref="UnauthorizedAccessException">The downloaded packages can't be listed.</exception>
    /// <exception cref="IOException">The downloaded packages can't be listed.</exception>
    MsixPackageName? FindStagedUpdate(MsixPackageName installed);

    /// <summary>
    /// Installs the downloaded package for the current user, closing the app first, including any
    /// background parts it runs. Unsaved work in the app is lost.
    /// </summary>
    Task<MsixFinishResult> FinishClosingAppAsync(MsixPackageName package, CancellationToken ct = default);
}
