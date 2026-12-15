using PatchPal.Core.Sources;
using PatchPal.Core.Tests.Sources;
using PatchPal.Core.Upgrading;

namespace PatchPal.Core.Tests.Upgrading;

/// <summary>
/// winget exits 0 for an MSIX app that is running, although Windows only downloaded the update and
/// holds it until the app closes. Such a result must say so, not "Succeeded".
/// </summary>
public class UpgradeRunnerWaitingTests
{
    private const string Id = "OpenAI.ChatGPT";
    private const string Staged = "OpenAI.Codex_26.1111.2228.0_x64__2p2nqsd0c76g0";

    private static (UpgradeRunner Runner, FakeProcessRunner Fake, FakeMsixDeployer Msix) Setup(bool staged = true)
    {
        var fake = new FakeProcessRunner { StdOut = WingetListDetailsParserTests.ChatGpt };
        var msix = new FakeMsixDeployer();
        if (staged) msix.Staged.Add(Staged);
        return (new UpgradeRunner([new WingetSource(fake)], msix: msix), fake, msix);
    }

    [Fact]
    public async Task RunningMsixApp_IsWaiting_NotSucceeded()
    {
        var (runner, fake, _) = Setup();

        var result = await runner.UpgradeAsync("winget", Id, "ChatGPT");

        Assert.False(result.Success);
        Assert.True(result.IsWaiting);
        Assert.Equal(Staged, result.WaitingPackage?.FullName);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("waiting for ChatGPT to close", result.Message);
        var list = fake.Calls[1];
        Assert.False(list.Elevated);
        Assert.Contains($"list --id {Id} --exact --details", list.Arguments);
    }

    [Fact]
    public async Task OnlyTheInstalledVersionOnDisk_IsSuccess()
    {
        var (runner, _, msix) = Setup(staged: false);
        msix.Staged.Add("OpenAI.Codex_26.1106.6628.0_x64__2p2nqsd0c76g0");
        var result = await runner.UpgradeAsync("winget", Id, "ChatGPT");
        Assert.True(result.Success);
        Assert.False(result.IsWaiting);
    }

    [Fact]
    public async Task HeldPackageWithAnotherArchitecture_IsStillFound()
    {
        // winget's version text and the installed architecture don't decide; what's on disk does.
        var (runner, _, msix) = Setup(staged: false);
        msix.Staged.Add("OpenAI.Codex_26.1111.2228.0_neutral__2p2nqsd0c76g0");
        var result = await runner.UpgradeAsync("winget", Id, "ChatGPT");
        Assert.Equal("OpenAI.Codex_26.1111.2228.0_neutral__2p2nqsd0c76g0", result.WaitingPackage?.FullName);
    }

    [Fact]
    public async Task NothingDownloadedOnDisk_KeepsWingetsResult()
    {
        var (runner, _, _) = Setup(staged: false);
        var result = await runner.UpgradeAsync("winget", Id, "ChatGPT");
        Assert.True(result.Success);
    }

    [Fact]
    public async Task DownloadsFolderUnreadable_SaysTheUpdateMayBeHeld()
    {
        // Not knowing must not read as a plain "Succeeded": that is the false success this check exists for.
        var (runner, _, msix) = Setup();
        msix.FindError = new UnauthorizedAccessException("Access to the path is denied.");

        var result = await runner.UpgradeAsync("winget", Id, "ChatGPT");

        Assert.True(result.Success);
        Assert.False(result.IsWaiting);
        Assert.Contains("couldn't check", result.Message);
        Assert.Contains("close ChatGPT", result.Message);
        Assert.Contains("Access to the path is denied.", result.Log);
    }

    [Fact]
    public async Task NotAnMsixApp_KeepsWingetsResult()
    {
        var (runner, fake, _) = Setup();
        fake.StdOut = "Git [Git.Git]\nLocal Identifier: ARP\\Machine\\X64\\Git_is1";
        var result = await runner.UpgradeAsync("winget", "Git.Git", "Git");
        Assert.True(result.Success);
    }

    [Fact]
    public async Task WithoutAnMsixDeployer_DoesNotLook()
    {
        var fake = new FakeProcessRunner { StdOut = WingetListDetailsParserTests.ChatGpt };
        var result = await new UpgradeRunner([new WingetSource(fake)]).UpgradeAsync(
            "winget", Id, "ChatGPT");
        Assert.True(result.Success);
        Assert.Single(fake.Calls);
    }

    [Fact]
    public async Task FailedUpgrade_IsNotChecked()
    {
        var (runner, fake, _) = Setup();
        fake.ExitCode = 1603;
        var result = await runner.UpgradeAsync("winget", Id, "ChatGPT");
        Assert.False(result.IsWaiting);
        Assert.Single(fake.Calls);
    }

    [Fact]
    public async Task Finish_InstallsTheWaitingPackage()
    {
        var (runner, _, msix) = Setup();
        var package = MsixPackageName.TryParse(Staged)!;

        var result = await runner.FinishWaitingAsync("winget", Id, "ChatGPT", package);

        Assert.True(result.Success);
        Assert.Equal([Staged], msix.Finished);
        Assert.Contains("Closed ChatGPT", result.Log);
    }

    [Fact]
    public async Task Finish_WindowsRefuses_IsAFailureWithItsReason()
    {
        var (runner, _, msix) = Setup();
        msix.FinishResult = new MsixFinishResult(false, "Windows couldn't finish the update (0x80073D02): in use");

        var result = await runner.FinishWaitingAsync("winget", Id, "ChatGPT", MsixPackageName.TryParse(Staged)!);

        Assert.False(result.Success);
        Assert.Contains("0x80073D02", result.Message);
    }

    [Fact]
    public async Task Finish_AHandBuiltName_NeverReachesWindows()
    {
        var (runner, _, msix) = Setup();
        var forged = MsixPackageName.TryParse(Staged)! with { Name = "..\\evil" };

        var result = await runner.FinishWaitingAsync("winget", Id, "ChatGPT", forged);

        Assert.False(result.Success);
        Assert.Empty(msix.Finished);
    }
}
