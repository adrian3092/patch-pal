using PatchPal.Core.Upgrading;

namespace PatchPal.Core.Sources;

/// <summary>A package manager that can say which MSIX package backs one of its installed apps.</summary>
public interface IInstalledMsixLookup
{
    /// <summary>
    /// The MSIX package installed for <paramref name="packageId"/>, or null when it isn't an MSIX app
    /// or that can't be told. The id must already be validated with <see cref="PackageIdValidator"/>.
    /// </summary>
    Task<MsixPackageName?> InstalledMsixAsync(string packageId, CancellationToken ct = default);
}
