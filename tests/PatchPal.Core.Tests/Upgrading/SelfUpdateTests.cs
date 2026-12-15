using PatchPal.Core.Sources;
using PatchPal.Core.Upgrading;

namespace PatchPal.Core.Tests.Upgrading;

/// <summary>
/// Patch Pal's own installer closes the running app, so its update can't run inside a batch: it
/// runs on its own after Patch Pal exits, then opens Patch Pal again.
/// </summary>
public class SelfUpdateTests
{
    [Theory]
    [InlineData("winget", "adrian3092.PatchPal", true)]
    [InlineData("WINGET", "ADRIAN3092.PATCHPAL", true)]
    [InlineData("winget", "Git.Git", false)]
    [InlineData("chocolatey", "adrian3092.PatchPal", false)]
    public void RecognisesPatchPalsOwnPackage(string source, string id, bool expected)
        => Assert.Equal(expected, SelfUpdate.IsPatchPal(source, id));

    [Fact]
    public void StartInfo_UpdatesThroughWinget_ThenOpensPatchPalAgain()
    {
        var psi = SelfUpdate.StartInfo(@"C:\Program Files\PatchPal\PatchPal.exe");

        Assert.Equal(WindowsTools.CmdPath, psi.FileName);
        Assert.Equal(Environment.SystemDirectory, psi.WorkingDirectory);   // cmd looks in its own folder first
        Assert.StartsWith("/d /s /c \"", psi.Arguments);
        Assert.False(psi.UseShellExecute);
        Assert.True(psi.CreateNoWindow);
        Assert.Contains("winget upgrade --id adrian3092.PatchPal --exact --source winget", psi.Arguments);
        Assert.Contains("--disable-interactivity -h", psi.Arguments);
        Assert.EndsWith("& start \"\" \"C:\\Program Files\\PatchPal\\PatchPal.exe\"\"", psi.Arguments);
    }

    [Theory]
    [InlineData(@"C:\Tools\100%PatchPal\PatchPal.exe")]
    [InlineData(@"C:\Odd""Name\PatchPal.exe")]
    [InlineData("")]
    public void StartInfo_DoesNotReopenAPathCmdWouldMisread(string path)
    {
        var psi = SelfUpdate.StartInfo(path);
        Assert.DoesNotContain("start", psi.Arguments);
        Assert.Contains("winget upgrade --id adrian3092.PatchPal", psi.Arguments);
    }
}
