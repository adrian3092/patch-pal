using Windows.Management.Deployment;

namespace PatchPal.Core.Upgrading;

/// <summary>
/// <see cref="IMsixDeployer"/> over Windows.Management.Deployment.PackageManager. Finishing
/// registers the package that is already unpacked under WindowsApps, so nothing is downloaded
/// again, and ForceTargetApplicationShutdown makes Windows close the app (and its background
/// services) instead of putting the update on hold once more.
/// </summary>
public sealed class MsixDeployer : IMsixDeployer
{
    private readonly string _packageRoot;

    public MsixDeployer(string? packageRoot = null)
    {
        _packageRoot = packageRoot
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
    }

    // Looks at what is unpacked on disk rather than guessing the name from winget's version text,
    // which often differs from the package's own version or architecture. Packages moved to
    // another drive aren't found here; such updates keep winget's own result. Listing WindowsApps
    // needs admin rights, which the app has; without them the check finds nothing.
    public MsixPackageName? FindStagedUpdate(MsixPackageName installed)
    {
        try
        {
            // The name and publisher id are validated by MsixPackageName, so they hold no wildcards.
            var folders = Directory.EnumerateDirectories(_packageRoot, $"{installed.Name}_*_{installed.PublisherId}")
                .Select(Path.GetFileName)
                .OfType<string>();
            return MsixPackageName.NewestUpdate(installed, folders);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public Task<MsixFinishResult> FinishClosingAppAsync(MsixPackageName package, CancellationToken ct = default)
        => MsixFinishWaiter.WaitAsync(token => RegisterAsync(package, token), () => IsInstalledForUser(package),
            MsixFinishWaiter.DefaultPollInterval, MsixFinishWaiter.DefaultTimeLimit, ct);

    private static async Task<MsixFinishResult> RegisterAsync(MsixPackageName package, CancellationToken ct)
    {
        try
        {
            var manager = new PackageManager();
            var result = await manager
                .RegisterPackageByFullNameAsync(package.FullName, null, DeploymentOptions.ForceTargetApplicationShutdown)
                .AsTask(ct);
            return result.IsRegistered
                ? new MsixFinishResult(true, "Succeeded.")
                : new MsixFinishResult(false, Reason(result.ErrorText, result.ExtendedErrorCode));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new MsixFinishResult(false, Reason(ex.Message, ex));
        }
    }

    // An empty user id means the user running Patch Pal. A package that is only downloaded is
    // installed for no user, so this turns true only once the update is in place.
    private static bool IsInstalledForUser(MsixPackageName package)
    {
        try
        {
            return new PackageManager().FindPackageForUser(string.Empty, package.FullName) is not null;
        }
        catch (Exception)
        {
            return false;   // can't tell; the reply or the time limit decides
        }
    }

    private static string Reason(string? text, Exception? error)
    {
        var code = error is null ? "" : $" (0x{(uint)error.HResult:X8})";
        var why = string.IsNullOrWhiteSpace(text) ? error?.Message : text;
        return $"Windows couldn't finish the update{code}: {why?.Trim()}";
    }
}
