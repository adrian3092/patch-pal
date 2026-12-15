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

    // A package's block starts with "Name [Id]", the name being free text (it may hold a colon).
    // Labeled lines read "Label: value", and no value winget prints ends in " [word]".
    [GeneratedRegex(@"\s\[(?<id>[^\[\]\s]+)\]$", RegexOptions.CultureInvariant)]
    private static partial Regex BlockHeader();

    /// <summary>
    /// The installed MSIX package, or null when the output isn't about an MSIX install of that id.
    /// Only the block for that id is read, so another package's identifier is never taken.
    /// </summary>
    public static MsixPackageName? InstalledMsix(string output, string packageId)
    {
        var inBlock = false;
        foreach (var raw in output.Split('\n'))
        {
            var line = raw.Trim();
            if (BlockHeader().Match(line) is { Success: true } header)
            {
                inBlock = header.Groups["id"].Value.Equals(packageId, StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (inBlock && MsixIdentifier().Match(line) is { Success: true } m)
                return MsixPackageName.TryParse(m.Groups["full"].Value);
        }
        return null;
    }
}
