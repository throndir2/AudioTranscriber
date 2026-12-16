using Xunit;
using System.Text.Json;

namespace AudioTranscriber.App.Tests;

public class AppUpdaterTests
{
    [Theory]
    [InlineData("Scenequill-v1.2.3-win-x64.zip", "AudioTranscriber-v1.2.3-win-x64.zip")]
    [InlineData("Scenequill-v1.2.3-linux-x64.tar.gz", "AudioTranscriber-v1.2.3-linux-x64.tar.gz")]
    [InlineData("scenequill_1.2.3_amd64.deb", "audiotranscriber_1.2.3_amd64.deb")]
    [InlineData("scenequill-1.2.3-1.x86_64.rpm", "audiotranscriber-1.2.3-1.x86_64.rpm")]
    public void PrefersScenequillAndPairsOnlyMatchingChecksums(string current, string legacy)
    {
        UpdateRelease? Select(params string[] files)
        {
            var root = JsonSerializer.SerializeToElement(new
            {
                assets = files.Select(name => new { name, browser_download_url = "https://example.org/" + name, size = 42 })
            });
            return AppUpdater.SelectAsset(root, "v1.2.3", new Version(1, 2, 3), current);
        }

        var both = Select(legacy, legacy + ".sha256", current + ".sha256", current);
        Assert.Equal("https://example.org/" + current, both?.ZipUrl);
        Assert.Equal(both?.ZipUrl + ".sha256", both?.ChecksumUrl);
        Assert.Equal("https://example.org/" + legacy, Select(legacy)?.ZipUrl);
        Assert.Null(Select(current, legacy + ".sha256")?.ChecksumUrl);
        Assert.Null(Select("unrelated.zip"));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("{}", false)]
    [InlineData("{", false)]
    [InlineData("""{"autoUpdate":"true"}""", false)]
    [InlineData("""{"autoUpdate":false}""", false)]
    [InlineData("""{"autoUpdate":true}""", true)]
    public void AutomaticUpdatesRequireSavedConsent(string? settings, bool expected)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            if (settings != null) File.WriteAllText(path, settings);
            Assert.Equal(expected, AppUpdater.LoadAutoUpdate(path));
        }
        finally { File.Delete(path); }
    }
}
