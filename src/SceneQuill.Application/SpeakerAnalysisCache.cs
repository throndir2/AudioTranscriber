using System.Security.Cryptography;
using System.Text.Json;
using SceneQuill.Core;
using SceneQuill.Diarization;

namespace SceneQuill.Application;

// Only acoustic evidence is reusable. Session identities can change between any two claims.
internal sealed class SpeakerAnalysisCache
{
    private const int MaxBytes = 32 * 1024 * 1024;
    private readonly OrderedDictionary<(Guid Session, string Hash), byte[]> entries = new();
    private int bytes;

    public async Task<SpeakerAnalysis> GetAsync(DiarizationRequest request, Func<Task<SpeakerAnalysis>> analyze,
        CancellationToken token)
    {
        await using var input = new FileStream(request.AudioPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
        if (request.SampleCount is <= 0 or > SherpaDiarizationService.MaximumSeconds * 16000 || input.Length != request.SampleCount * 2)
            throw new InvalidDataException("Invalid speaker analysis window.");
        var key = (request.SessionId, Convert.ToHexString(await SHA256.HashDataAsync(input, token)));
        byte[]? cached;
        lock (entries) entries.TryGetValue(key, out cached);
        if (cached is not null)
            return JsonSerializer.Deserialize<SpeakerAnalysis>(cached) ?? throw new InvalidDataException("Missing cached analysis.");

        var analysis = await analyze();
        var data = JsonSerializer.SerializeToUtf8Bytes(analysis);
        lock (entries)
        {
            token.ThrowIfCancellationRequested();
            if (!entries.TryAdd(key, data)) return analysis;
            bytes += data.Length;
            while (bytes > MaxBytes || entries.Count > 4096)
            {
                bytes -= entries.GetAt(0).Value.Length;
                entries.RemoveAt(0);
            }
        }
        return analysis;
    }

    public void Forget(Guid session)
    {
        lock (entries)
            foreach (var key in entries.Keys.Where(k => k.Session == session).ToArray())
            {
                bytes -= entries[key].Length;
                entries.Remove(key);
            }
    }

    public void Clear()
    {
        lock (entries)
        {
            entries.Clear();
            bytes = 0;
        }
    }
}
