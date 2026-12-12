using System.Text.RegularExpressions;

namespace PatchPal.Core.Upgrading;

/// <summary>
/// An MSIX package full name, "Name_Version_Architecture_ResourceId_PublisherId", for example
/// "OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0". Parsing doubles as validation: only names
/// of this exact shape are ever handed to the Windows package manager.
/// </summary>
public sealed partial record MsixPackageName(
    string Name, Version Version, string Architecture, string ResourceId, string PublisherId)
{
    [GeneratedRegex(
        @"^(?<name>[A-Za-z0-9.\-]{3,50})_(?<ver>\d{1,5}\.\d{1,5}\.\d{1,5}\.\d{1,5})_(?<arch>x86|x64|arm|arm64|neutral)_(?<res>[A-Za-z0-9.\-~]{0,30})_(?<pub>[a-z0-9]{13})$",
        RegexOptions.CultureInvariant)]
    private static partial Regex FullNamePattern();

    public string FullName => $"{Name}_{Version}_{Architecture}_{ResourceId}_{PublisherId}";

    public static MsixPackageName? TryParse(string? fullName)
    {
        if (fullName is null) return null;
        var m = FullNamePattern().Match(fullName);
        if (!m.Success || !TryParseMsixVersion(m.Groups["ver"].Value, out var version)) return null;
        return new MsixPackageName(m.Groups["name"].Value, version, m.Groups["arch"].Value,
            m.Groups["res"].Value, m.Groups["pub"].Value);
    }

    /// <summary>
    /// Reads a version the way MSIX stores it: up to four whole numbers, each at most 65535, with
    /// missing parts as 0 ("2.19675.1" is 2.19675.1.0). Anything else is not an MSIX version.
    /// </summary>
    public static bool TryParseMsixVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text.Trim().Split('.');
        if (parts.Length > 4) return false;
        var numbers = new int[4];
        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length is 0 or > 5 || !parts[i].All(char.IsAsciiDigit)) return false;
            numbers[i] = int.Parse(parts[i], System.Globalization.CultureInfo.InvariantCulture);
            if (numbers[i] > ushort.MaxValue) return false;
        }
        version = new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
        return true;
    }

    /// <summary>
    /// The newest of <paramref name="fullNames"/> that is a later version of the same app as
    /// <paramref name="installed"/>: same name, publisher and resource id, any architecture (a
    /// package that matches the installed one's architecture wins a tie). Names that don't parse are
    /// skipped. Returns null when none is newer.
    /// </summary>
    public static MsixPackageName? NewestUpdate(MsixPackageName installed, IEnumerable<string> fullNames)
        => fullNames.Select(TryParse)
            .OfType<MsixPackageName>()
            .Where(p => p.Name.Equals(installed.Name, StringComparison.OrdinalIgnoreCase)
                && p.PublisherId == installed.PublisherId
                && p.ResourceId.Equals(installed.ResourceId, StringComparison.OrdinalIgnoreCase)
                && p.Version > installed.Version)
            .OrderByDescending(p => p.Version)
            .ThenByDescending(p => p.Architecture.Equals(installed.Architecture, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();
}