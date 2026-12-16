using Xunit;

namespace AudioTranscriber.App.Tests;

public class AppUpdaterTests
{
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
