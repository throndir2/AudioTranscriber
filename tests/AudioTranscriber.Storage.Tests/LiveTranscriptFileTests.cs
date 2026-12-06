using AudioTranscriber.Storage;
using Xunit;

namespace AudioTranscriber.Storage.Tests;

public sealed class LiveTranscriptFileTests
{
    private static StoredSession Session(string name, DateTime localStart) =>
        new(Guid.NewGuid(), name, "", new DateTimeOffset(localStart).ToUniversalTime(), "Recording", false, "p", "en", null, 0);

    [Fact]
    public void DefaultSessionNameGetsSecondPrecisionTimestamp()
    {
        var start = new DateTime(2026, 10, 9, 14, 5, 30, DateTimeKind.Local);
        Assert.Equal("Session 2026-10-09 14-05-30.txt", LiveTranscriptFile.FileName(Session("Session 2026-10-09 14:05", start)));
    }

    [Fact]
    public void TwoSessionsInSameMinuteGetDistinctFileNames()
    {
        var first = Session("Session 2026-10-09 14:05", new DateTime(2026, 10, 9, 14, 5, 10, DateTimeKind.Local));
        var second = Session("Session 2026-10-09 14:05", new DateTime(2026, 10, 9, 14, 5, 45, DateTimeKind.Local));
        Assert.Equal("Session 2026-10-09 14-05-10.txt", LiveTranscriptFile.FileName(first));
        Assert.Equal("Session 2026-10-09 14-05-45.txt", LiveTranscriptFile.FileName(second));
    }

    [Fact]
    public void CustomNameGetsTheStartDateAndTime()
    {
        var start = new DateTime(2026, 10, 9, 14, 5, 30, DateTimeKind.Local);
        Assert.Equal("Standup 2026-10-09 14-05-30.txt", LiveTranscriptFile.FileName(Session("Standup", start)));
    }

    [Fact]
    public void FolderSettingGetsOneFilePerSessionAndFileSettingStaysFixed()
    {
        var session = Session("Standup", new DateTime(2026, 10, 9, 14, 5, 0, DateTimeKind.Local));
        var folder = Path.Combine(Path.GetTempPath(), "Live transcripts");
        Assert.Equal(Path.Combine(folder, "Standup 2026-10-09 14-05-00.txt"), LiveTranscriptFile.TargetPath(folder, session));
        var file = Path.Combine(Path.GetTempPath(), "fixed-live.txt");
        Assert.Equal(file, LiveTranscriptFile.TargetPath(file, session));
    }

    [Fact]
    public void AvoidOverwriteAppendsNumericSuffixWhenFileExists()
    {
        var folder = Path.Combine(Path.GetTempPath(), "at-live-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var session = Session("Standup", new DateTime(2026, 10, 9, 14, 5, 30, DateTimeKind.Local));
            var first = LiveTranscriptFile.TargetPath(folder, session, avoidOverwrite: true);
            Assert.Equal(Path.Combine(folder, "Standup 2026-10-09 14-05-30.txt"), first);
            File.WriteAllText(first, "old transcript");

            var second = LiveTranscriptFile.TargetPath(folder, session, avoidOverwrite: true);
            Assert.Equal(Path.Combine(folder, "Standup 2026-10-09 14-05-30 (2).txt"), second);
            File.WriteAllText(second, "second transcript");

            var third = LiveTranscriptFile.TargetPath(folder, session, avoidOverwrite: true);
            Assert.Equal(Path.Combine(folder, "Standup 2026-10-09 14-05-30 (3).txt"), third);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }
}
