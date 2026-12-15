using System.Runtime.InteropServices;
using PatchPal.Core.Sources;

namespace PatchPal.Core.Upgrading;

/// <summary>
/// Dispatches an upgrade to the owning package source. Validates the package id, and the
/// repository the update comes from, BEFORE any process is launched (ported v1 security
/// fix b95dca8) and translates exit codes into human-readable messages.
/// On an ARM PC, a failed winget update is checked for a missing ARM64 installer: winget then
/// falls back to an x64 installer, which many apps (VPNs, disk encryption) refuse on ARM.
/// When winget reports success for an MSIX app that is running, Windows has only downloaded the
/// update and holds it until the app closes; that result comes back as waiting, not succeeded.
/// </summary>
public sealed class UpgradeRunner(
    IEnumerable<IPackageSource> sources, Architecture? machineArchitecture = null, IMsixDeployer? msix = null)
{
    private readonly Dictionary<string, IPackageSource> _sources =
        sources.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);

    private readonly bool _isArmPc = (machineArchitecture ?? RuntimeInformation.OSArchitecture) == Architecture.Arm64;

    // Failures with a clear cause of their own: the installer was cancelled, there's no network,
    // or the UAC prompt was declined.
    private static readonly HashSet<int> OwnCauseExitCodes = [1602, -1978334969, -2147023673];

    internal const string NoArm64InstallerMessage =
        "winget has no ARM64 installer for this app, and the one it has can't install on this ARM PC. " +
        "Update it from within the app or with the publisher's ARM64 installer.";

    internal static string WaitingMessage(string displayName) =>
        $"Downloaded, but Windows is waiting for {displayName} to close before it can finish.";

    public async Task<UpgradeResult> UpgradeAsync(
        string source, string packageId, string displayName, string? repository = null, CancellationToken ct = default)
    {
        if (!PackageIdValidator.IsSafe(packageId))
            return new UpgradeResult(displayName, packageId, source, false, null,
                "Refused: package id contains unexpected characters.", "");

        if (repository is not null && !PackageIdValidator.IsSafe(repository))
            return new UpgradeResult(displayName, packageId, source, false, null,
                "Refused: package source name contains unexpected characters.", "");

        if (!_sources.TryGetValue(source, out var src))
            return new UpgradeResult(displayName, packageId, source, false, null,
                $"Unknown package source '{source}'.", "");

        try
        {
            var proc = await src.RunUpgradeAsync(packageId, repository, ct);
            var log = string.Join('\n', new[] { proc.StdOut, proc.StdErr }.Where(s => !string.IsNullOrWhiteSpace(s))).Trim();
            var message = UpgradeExitMessages.Translate(source, proc.ExitCode);
            if (proc.ExitCode is { } code && code != 0 && await LacksArm64InstallerAsync(src, packageId, repository, code, ct))
            {
                log = $"{log}\n\n{source}: {message}".Trim();
                message = NoArm64InstallerMessage;
            }
            if (proc.ExitCode == 0)
            {
                var check = await CheckMsixAsync(src, packageId, ct);
                if (check.Waiting is { } waiting)
                    return new UpgradeResult(displayName, packageId, source, false, proc.ExitCode,
                        WaitingMessage(displayName), log) { WaitingPackage = waiting };
                if (check.Error is { } error)
                    return new UpgradeResult(displayName, packageId, source, true, proc.ExitCode,
                        UncheckedMessage(displayName), $"{log}\n\nCouldn't look for a held update: {error}".Trim())
                    { MayBeHeld = true };
            }
            return new UpgradeResult(displayName, packageId, source,
                proc.ExitCode == 0, proc.ExitCode, message, log);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return new UpgradeResult(displayName, packageId, source, false, null,
                "Elevation was declined (UAC prompt cancelled).", "");
        }
        catch (Exception ex)
        {
            // Most commonly the user declined the UAC elevation prompt.
            return new UpgradeResult(displayName, packageId, source, false, null, ex.Message, "");
        }
    }

    /// <summary>
    /// Closes the app and installs the update Windows was holding for it. Unsaved work in the app
    /// is lost, so callers ask the user first.
    /// </summary>
    public async Task<UpgradeResult> FinishWaitingAsync(
        string source, string packageId, string displayName, MsixPackageName package, CancellationToken ct = default)
    {
        // Parsing again keeps a hand-built name from reaching the package manager.
        if (msix is null || MsixPackageName.TryParse(package.FullName) is not { } checkedName)
            return new UpgradeResult(displayName, packageId, source, false, null,
                "This update can't be finished from Patch Pal. Close the app to let Windows finish it.", "");

        var result = await msix.FinishClosingAppAsync(checkedName, ct);
        var log = result.Success ? $"Closed {displayName} and installed {checkedName.FullName}." : result.Message;
        return new UpgradeResult(displayName, packageId, source, result.Success, null, result.Message, log);
    }

    internal static string UncheckedMessage(string displayName) =>
        $"Succeeded, but Patch Pal couldn't check whether Windows is holding the update until {displayName} closes. " +
        $"If the version doesn't change, close {displayName} and Windows will finish it.";

    private sealed record MsixCheck(MsixPackageName? Waiting, string? Error);

    private static readonly MsixCheck NothingHeld = new(null, null);

    // The update is on hold when a later version of the installed package is already unpacked on
    // disk, waiting to be installed. What's on disk decides, not winget's version text, which can
    // differ from the package's own version or architecture.
    private async Task<MsixCheck> CheckMsixAsync(IPackageSource src, string packageId, CancellationToken ct)
    {
        if (msix is null || src is not IInstalledMsixLookup lookup) return NothingHeld;
        MsixPackageName? installed;
        try
        {
            installed = await lookup.InstalledMsixAsync(packageId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return NothingHeld;   // not known to be an MSIX app; winget's own result stands
        }
        if (installed is null) return NothingHeld;
        try
        {
            return new MsixCheck(msix.FindStagedUpdate(installed), null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An MSIX app whose downloads can't be seen: say so rather than claim plain success.
            return new MsixCheck(null, ex.Message);
        }
    }

    private async Task<bool> LacksArm64InstallerAsync(
        IPackageSource src, string packageId, string? repository, int exitCode, CancellationToken ct)
    {
        if (!_isArmPc || OwnCauseExitCodes.Contains(exitCode) || src is not IInstallerArchitectureCheck check) return false;
        // Microsoft Store listings show no installer hash, so only winget's own catalog can be asked.
        var catalog = repository ?? "winget";
        if (!catalog.Equals("winget", StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            return await check.HasInstallerForAsync(packageId, catalog, "arm64", ct) == false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;   // the check is a courtesy; the installer's own reason still stands
        }
    }
}
