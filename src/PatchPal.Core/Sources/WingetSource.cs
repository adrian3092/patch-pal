using PatchPal.Core.Models;
using PatchPal.Core.Upgrading;

namespace PatchPal.Core.Sources;

public sealed class WingetSource(IProcessRunner runner) : IPackageSource, IInstallerArchitectureCheck, IInstalledMsixLookup
{
    public string Name => "winget";
    public string ExecutableName => "winget";

    public bool IsInstalled() => runner.CommandExists(ExecutableName);

    public async Task<IReadOnlyList<UpgradeCandidate>> ListOutdatedAsync(CancellationToken ct = default)
    {
        var result = await runner.RunAsync("winget", "upgrade --include-unknown --accept-source-agreements", ct);
        var upgrades = WingetOutputParser.Parse(result.StdOut);
        if (upgrades.Count > 0) return upgrades;
        // A non-zero exit with no parsable table means the query itself failed (e.g. the
        // winget alias couldn't be executed). Never report that as "no updates"; throw so
        // ScanService surfaces a warning instead.
        if (result.ExitCode != 0)
            throw new InvalidOperationException(SourceErrors.FirstLine(result.StdErr) ?? $"exit code {result.ExitCode}");
        // Likewise when winget printed a table the parser couldn't read (a format change).
        if (WingetOutputParser.ContainsTable(result.StdOut))
            throw new InvalidOperationException("couldn't read winget's list of updates");
        return upgrades;
    }

    // From the source the update was listed under: Microsoft Store apps come from "msstore", and the
    // user may have added sources of their own. winget's own catalog when the list didn't say.
    public Task<ProcessResult> RunUpgradeAsync(string packageId, string? repository = null, CancellationToken ct = default)
        => runner.RunElevatedAsync("winget",
            $"upgrade --id {packageId} --exact --source {repository ?? "winget"} --accept-package-agreements --accept-source-agreements --disable-interactivity -h", ct);

    // Only reads the catalog, so it needs no admin rights.
    public async Task<bool?> HasInstallerForAsync(string packageId, string repository, string architecture, CancellationToken ct = default)
    {
        var result = await runner.RunAsync("winget",
            $"show --id {packageId} --exact --source {repository} --architecture {architecture} --accept-source-agreements --disable-interactivity", ct);
        return WingetShowParser.HasInstaller(result.StdOut, packageId);
    }

    // Only reads what's installed, so it needs no admin rights.
    public async Task<MsixPackageName?> InstalledMsixAsync(string packageId, CancellationToken ct = default)
    {
        var result = await runner.RunAsync("winget",
            $"list --id {packageId} --exact --details --accept-source-agreements --disable-interactivity", ct);
        return WingetListDetailsParser.InstalledMsix(result.StdOut, packageId);
    }
}
