using PatchPal.Core.Persistence;

namespace PatchPal.Core.Tests.Persistence;

public class JsonFileStoreTests : IDisposable
{
    private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory();
    public void Dispose() => _dir.Delete(recursive: true);

    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private string Make(string name, TimeSpan age)
    {
        var path = Path.Combine(_dir.FullName, name);
        File.WriteAllText(path, "x");
        File.SetLastWriteTimeUtc(path, Now - age);
        return path;
    }

    [Fact]
    public void DeleteStaleTemps_RemovesOldLeftoversOfInterruptedSaves()
    {
        var old = Make("history.json.0123456789abcdef0123456789abcdef.tmp", TimeSpan.FromDays(2));

        JsonFileStore.DeleteStaleTemps(_dir.FullName, Now);

        Assert.False(File.Exists(old));
    }

    [Fact]
    public void DeleteStaleTemps_KeepsASaveThatMayStillBeRunning()
    {
        // Another Patch Pal (a scheduled report) may be mid-save right now.
        var fresh = Make("settings.json.0123456789abcdef0123456789abcdef.tmp", TimeSpan.FromMinutes(5));

        JsonFileStore.DeleteStaleTemps(_dir.FullName, Now);

        Assert.True(File.Exists(fresh));
    }

    [Theory]
    [InlineData("history.json")]
    [InlineData("history.json.20261002-224458.bak")]
    [InlineData("notes.tmp")]
    [InlineData("history.json.not-a-guid.tmp")]
    public void DeleteStaleTemps_LeavesOtherFilesAlone(string name)
    {
        var other = Make(name, TimeSpan.FromDays(30));

        JsonFileStore.DeleteStaleTemps(_dir.FullName, Now);

        Assert.True(File.Exists(other));
    }

    [Fact]
    public void DeleteStaleTemps_MissingFolder_IsFine()
        => JsonFileStore.DeleteStaleTemps(Path.Combine(_dir.FullName, "nope"), Now);
}
