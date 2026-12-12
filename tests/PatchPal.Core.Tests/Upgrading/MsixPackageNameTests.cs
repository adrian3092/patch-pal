using PatchPal.Core.Upgrading;

namespace PatchPal.Core.Tests.Upgrading;

public class MsixPackageNameTests
{
    [Fact]
    public void Parses_AnAppPackage()
    {
        var name = MsixPackageName.TryParse("OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0");

        Assert.NotNull(name);
        Assert.Equal("OpenAI.Codex", name.Name);
        Assert.Equal(new Version(26, 1106, 6628, 0), name.Version);
        Assert.Equal("x64", name.Architecture);
        Assert.Equal("", name.ResourceId);
        Assert.Equal("2p2nqsd0c76g0", name.PublisherId);
        Assert.Equal("OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0", name.FullName);
    }

    [Fact]
    public void Parses_ABundle()
    {
        var name = MsixPackageName.TryParse("Microsoft.WindowsTerminal_3001.25.3131.0_neutral_~_8wekyb3d8bbwe");
        Assert.Equal("~", name?.ResourceId);
    }

    [Fact]
    public void ANewVersion_KeepsTheRestOfTheName()
    {
        var installed = MsixPackageName.TryParse("Claude_5.11492.5.0_x64__pzs8sxrjxfjjc")!;
        Assert.Equal("Claude_5.12000.1.0_x64__pzs8sxrjxfjjc", (installed with { Version = new Version(5, 12000, 1, 0) }).FullName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Claude")]
    [InlineData("Claude_5.11492.5_x64__pzs8sxrjxfjjc")]                  // MSIX versions have four parts
    [InlineData("Claude_5.70000.5.0_x64__pzs8sxrjxfjjc")]                // each at most 65535
    [InlineData("Claude_5.11492.5.0_sparc__pzs8sxrjxfjjc")]
    [InlineData("Claude_5.11492.5.0_x64__PZS8SXRJXFJJC")]                // publisher ids are lowercase
    [InlineData("Claude_5.11492.5.0_x64__pzs8sxrjxfjjc & calc")]
    [InlineData("..\\..\\Windows_5.11492.5.0_x64__pzs8sxrjxfjjc")]
    public void Rejects_AnythingElse(string? fullName)
        => Assert.Null(MsixPackageName.TryParse(fullName));

    [Theory]
    [InlineData("26.1111.2228.0", 26, 1111, 2228, 0)]
    [InlineData("2.19675.1", 2, 19675, 1, 0)]                            // winget may drop the last part
    [InlineData("5", 5, 0, 0, 0)]
    public void ReadsMsixVersions(string text, int a, int b, int c, int d)
    {
        Assert.True(MsixPackageName.TryParseMsixVersion(text, out var version));
        Assert.Equal(new Version(a, b, c, d), version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown")]
    [InlineData("1.2.3.4.5")]
    [InlineData("1.70000")]
    [InlineData("1.2-beta")]
    [InlineData("< 1.2")]
    public void RejectsOtherVersions(string? text)
        => Assert.False(MsixPackageName.TryParseMsixVersion(text, out _));

    private static readonly MsixPackageName Installed = MsixPackageName.TryParse("OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0")!;

    [Fact]
    public void NewestUpdate_PicksTheHighestLaterVersion()
    {
        var found = MsixPackageName.NewestUpdate(Installed,
        [
            "OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0",
            "OpenAI.Codex_26.1111.2228.0_x64__2p2nqsd0c76g0",
            "OpenAI.Codex_26.1109.1.0_x64__2p2nqsd0c76g0",
        ]);
        Assert.Equal("OpenAI.Codex_26.1111.2228.0_x64__2p2nqsd0c76g0", found?.FullName);
    }

    [Fact]
    public void NewestUpdate_OnATie_PrefersTheInstalledArchitecture()
    {
        var found = MsixPackageName.NewestUpdate(Installed,
            ["OpenAI.Codex_26.1111.2228.0_arm64__2p2nqsd0c76g0", "OpenAI.Codex_26.1111.2228.0_x64__2p2nqsd0c76g0"]);
        Assert.Equal("x64", found?.Architecture);
    }

    [Theory]
    [InlineData("OpenAI.Codex_26.1100.0.0_x64__2p2nqsd0c76g0")]          // older
    [InlineData("OpenAI.Codex_26.1111.2228.0_x64__aaaaaaaaaaaaa")]       // another publisher
    [InlineData("OpenAI.Other_26.1111.2228.0_x64__2p2nqsd0c76g0")]       // another app
    [InlineData("OpenAI.Codex_26.1111.2228.0_x64_split.scale-200_2p2nqsd0c76g0")] // a resource pack
    [InlineData("not a package")]
    public void NewestUpdate_IgnoresWhatIsNotALaterVersionOfTheSameApp(string folder)
        => Assert.Null(MsixPackageName.NewestUpdate(Installed, [folder]));
}