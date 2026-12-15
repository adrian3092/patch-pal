using PatchPal.Core.Upgrading;

namespace PatchPal.Core.Tests.Upgrading;

/// <summary>
/// After an over-the-shoulder UAC prompt Patch Pal runs as the admin who typed the password, not as
/// the person signed in. Closing and installing an app's held update then acts for the wrong account.
/// </summary>
public class SignedInAccountTests
{
    [Theory]
    [InlineData("DESKTOP-1", "Owner", @"DESKTOP-1\Owner", true)]
    [InlineData("desktop-1", "owner", @"DESKTOP-1\Owner", true)]       // Windows names ignore case
    [InlineData("DESKTOP-1", "Kid", @"DESKTOP-1\Admin", false)]         // over-the-shoulder prompt
    [InlineData("HOME", "Owner", @"DESKTOP-1\Owner", false)]            // same name, another domain
    public void Compare_ReadsTheSessionAccount(string domain, string user, string process, bool same)
        => Assert.Equal(same, SignedInAccount.IsSame(domain, user, process));

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("DESKTOP-1", "")]
    public void NoOneSignedIn_IsUnknown(string? domain, string? user)
        => Assert.Null(SignedInAccount.IsSame(domain, user, @"DESKTOP-1\Owner"));

    [Fact]
    public async Task RunningAsAnotherAccount_DoesNotCloseTheApp()
    {
        var deployer = new MsixDeployer(packageRoot: null, runsAsSignedInUser: () => false);
        var package = MsixPackageName.TryParse("OpenAI.Codex_26.1111.2228.0_x64__2p2nqsd0c76g0")!;

        var result = await deployer.FinishClosingAppAsync(package);

        Assert.False(result.Success);
        Assert.Contains("another account", result.Message);
    }
}
