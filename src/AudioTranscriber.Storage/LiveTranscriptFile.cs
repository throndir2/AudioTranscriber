using System.Text;

namespace AudioTranscriber.Storage;

// A continuously refreshed plain-text mirror of a session transcript that other
// applications (for example VS Code) can open and read while it is being written.
public static class LiveTranscriptFile
{
    private static readonly UTF8Encoding Utf8 = new(false);

    // The setting is a folder (each session gets its own file named after the session) or one fixed file path.
    public static bool IsFolder(string setting)
    {
        var path = setting.Trim();
        return Directory.Exists(path) || !Path.HasExtension(path) ||
            path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar);
    }

    public static string TargetPath(string setting, StoredSession session, bool avoidOverwrite = false)
    {
        var trimmed = setting.Trim();
        if (!IsFolder(trimmed)) return trimmed;
        var basePath = Path.Combine(trimmed, FileName(session));
        if (!avoidOverwrite || !File.Exists(basePath)) return basePath;
        var directory = Path.GetDirectoryName(basePath) ?? "";
        var stem = Path.GetFileNameWithoutExtension(basePath);
        var extension = Path.GetExtension(basePath);
        for (var n = 2; ; n++)
        {
            var candidate = Path.Combine(directory, $"{stem} ({n}){extension}");
            if (!File.Exists(candidate)) return candidate;
        }
    }

    // The session name plus its start date and time (to the second), so every session gets its own file.
    public static string FileName(StoredSession session)
    {
        var created = session.CreatedUtc.ToLocalTime();
        var fullStamp = created.ToString("yyyy-MM-dd HH-mm-ss");
        var fullColonStamp = created.ToString("yyyy-MM-dd HH:mm:ss");
        var minuteColonStamp = created.ToString("yyyy-MM-dd HH:mm");
        var minuteDashStamp = created.ToString("yyyy-MM-dd HH-mm");
        var name = session.Name.Trim();
        if (name.Contains(fullColonStamp, StringComparison.Ordinal) || name.Contains(fullStamp, StringComparison.Ordinal))
        {
            // Already has full date and time with seconds.
        }
        else if (name.Contains(minuteColonStamp, StringComparison.Ordinal))
            name = name.Replace(minuteColonStamp, fullStamp, StringComparison.Ordinal);
        else if (name.Contains(minuteDashStamp, StringComparison.Ordinal))
            name = name.Replace(minuteDashStamp, fullStamp, StringComparison.Ordinal);
        else
            name = (name + " " + fullStamp).Trim();
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(name.Select(c => c == ':' || invalid.Contains(c) ? '-' : c).ToArray()).Trim().TrimEnd('.');
        return (safe.Length == 0 ? "live-transcript" : safe) + ".txt";
    }

    public static string Render(LibraryStore store, Guid sessionId) => Render(store, sessionId, out _);

    public static string Render(LibraryStore store, Guid sessionId, out int rowCount)
    {
        var session = store.GetSession(sessionId);
        var text = new StringBuilder();
        text.AppendLine(session.Name).Append("Source language: ").AppendLine(session.Language).AppendLine();
        rowCount = 0;
        foreach (var line in TranscriptLine.Group(store.EnumerateTranscript(sessionId)))
        {
            text.AppendLine(TranscriptExporter.TextLine(line));
            rowCount++;
        }
        return text.ToString();
    }

    // Rewrites in place without taking an exclusive lock: readers may keep the file open,
    // and a reader holding it open never blocks the next update. Returns the file length on disk.
    public static long Write(string path, string content)
    {
        var fullPath = Path.GetFullPath(path);
        if (Path.GetDirectoryName(fullPath) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
        var bytes = Utf8.GetBytes(content);
        using var stream = new FileStream(fullPath, FileMode.OpenOrCreate, FileAccess.Write,
            FileShare.ReadWrite | FileShare.Delete);
        stream.Write(bytes);
        stream.SetLength(bytes.Length);
        stream.Flush(true);
        return stream.Length;
    }
}
