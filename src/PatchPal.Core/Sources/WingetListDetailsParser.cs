using System.Text.RegularExpressions;
using PatchPal.Core.Upgrading;

namespace PatchPal.Core.Sources;

/// <summary>
/// Reads `winget list --id X --exact --details`. Its labels are translated into the Windows display
/// language, so the parser reads what isn't: the package id in brackets, and an MSIX app's local
/// identifier, which winget always writes as "MSIX\" followed by the installed package's full name.
/// </summary>
public static partial class WingetListDetailsParser
{
    [GeneratedRegex(@"MSIX\\(?<full>\S+)", RegexOptions.CultureInvariant)]
    private static partial Regex MsixIdentifier();

    /// <summary>The installed MSIX package, or null when the output isn't about an MSIX install of that id.</summary>
    public static MsixPackageName? InstalledMsix(string output, string packageId)
    {
        if (!output.Contains($"[{packageId}]", StringComparison.OrdinalIgnoreCase)) return null;
        var m = MsixIdentifier().Match(output);
        return m.Success ? MsixPackageName.TryParse(m.Groups["full"].Value) : null;
    }
}
