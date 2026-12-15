using PatchPal.Core.Sources;

namespace PatchPal.Core.Tests.Sources;

public class WingetListDetailsParserTests
{
    // `winget list --id OpenAI.ChatGPT --exact --details`, winget 1.29, English.
    public const string ChatGpt = """
        ChatGPT [OpenAI.ChatGPT]
        Version: 26.1106.6628.0
        Local Identifier: MSIX\OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0
        Package Family Name: openai.codex_2p2nqsd0c76g0
        Installer Category: msix
        Installed Architecture: X64
        Installed Location: C:\Program Files\WindowsApps\OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0
        Origin Source: winget
        """;

    [Fact]
    public void ReadsTheInstalledMsixPackage()
    {
        var package = WingetListDetailsParser.InstalledMsix(ChatGpt, "OpenAI.ChatGPT");
        Assert.Equal("OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0", package?.FullName);
    }

    [Fact]
    public void LabelsInAnotherLanguage_DoNotMatter()
    {
        const string german = """
            ChatGPT [OpenAI.ChatGPT]
            Version: 26.1106.6628.0
            Lokaler Bezeichner: MSIX\OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0
            """;
        Assert.NotNull(WingetListDetailsParser.InstalledMsix(german, "OpenAI.ChatGPT"));
    }

    [Fact]
    public void AnAppInstalledAnotherWay_IsNotMsix()
    {
        const string git = """
            Git [Git.Git]
            Version: 2.47.0
            Local Identifier: ARP\Machine\X64\Git_is1
            Installer Category: inno
            """;
        Assert.Null(WingetListDetailsParser.InstalledMsix(git, "Git.Git"));
    }

    [Fact]
    public void OutputAboutAnotherPackage_IsIgnored()
        => Assert.Null(WingetListDetailsParser.InstalledMsix(ChatGpt, "Anthropic.Claude"));

    [Fact]
    public void AnotherPackagesMsixLine_BeforeTheRightBlock_IsNotTaken()
    {
        const string two = """
            Codex Helper [OpenAI.CodexHelper]
            Version: 1.0.0.0
            Local Identifier: MSIX\OpenAI.CodexHelper_1.0.0.0_x64__2p2nqsd0c76g0

            ChatGPT [OpenAI.ChatGPT]
            Version: 26.1106.6628.0
            Local Identifier: MSIX\OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0
            """;
        var package = WingetListDetailsParser.InstalledMsix(two, "OpenAI.ChatGPT");
        Assert.Equal("OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0", package?.FullName);
    }

    [Fact]
    public void AnotherPackagesMsixLine_AfterANonMsixBlock_IsNotTaken()
    {
        const string two = """
            Git [Git.Git]
            Version: 2.47.0
            Local Identifier: ARP\Machine\X64\Git_is1

            Codex Helper [OpenAI.CodexHelper]
            Local Identifier: MSIX\OpenAI.CodexHelper_1.0.0.0_x64__2p2nqsd0c76g0
            """;
        Assert.Null(WingetListDetailsParser.InstalledMsix(two, "Git.Git"));
    }

    [Fact]
    public void ANameWithAColon_IsStillFound()
    {
        const string colon = """
            Foo: The App [Pub.Foo]
            Version: 1.0.0.0
            Local Identifier: MSIX\Pub.Foo_1.0.0.0_x64__abcdefghijklm
            """;
        Assert.Equal("Pub.Foo_1.0.0.0_x64__abcdefghijklm",
            WingetListDetailsParser.InstalledMsix(colon, "Pub.Foo")?.FullName);
    }

    [Fact]
    public void ProgressSpinnerBeforeTheHeader_IsTolerated()
    {
        var spun = "\r   - \r   \\ \r   | \r" + ChatGpt;
        Assert.NotNull(WingetListDetailsParser.InstalledMsix(spun, "OpenAI.ChatGPT"));
    }

    [Fact]
    public void NoMatch_IsIgnored()
        => Assert.Null(WingetListDetailsParser.InstalledMsix("No installed package found matching input criteria.", "OpenAI.ChatGPT"));
}
