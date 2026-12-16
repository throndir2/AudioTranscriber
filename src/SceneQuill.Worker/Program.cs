using SceneQuill.Diarization;

namespace SceneQuill.Worker;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            if (args is ["--install-models", var directory])
            {
                await DiarizationModels.InstallAsync(directory);
                Console.WriteLine("Verified local models installed (artifact download budget: 33,488,994 bytes; see bundled model notices).");
                return 0;
            }
            if (args is ["--parakeet-server", var runtime, var model, var provider])
            {
                try { return await ParakeetGpuServer.RunAsync(runtime, model, provider, Console.In, Console.Out); }
                catch (Exception error) when (error is not OutOfMemoryException)
                {
                    // Native CUDA/ONNX Runtime messages (e.g. "no CUDA-capable device") explain why the GPU can't be used.
                    Console.Error.WriteLine($"{error.GetType().Name}: {error.Message}");
                    return 1;
                }
            }
            if (args is ["--speaker-server"])
                return await ServeSpeakersAsync();
            if (args is ["--embed", var embedRequestPath, var embedResultPath])
            {
                var embed = await DiarizationWorkerProtocol.ReadAsync<SpeakerEmbeddingWorkerRequest>(embedRequestPath);
                if (embed.Version != DiarizationWorkerProtocol.Version) throw new InvalidDataException("Unsupported worker protocol.");
                await using var embedder = new SherpaDiarizationService(embed.Models);
                var vectors = await embedder.EmbedAsync(embed.AudioPath, embed.SampleCount, embed.Clips);
                SherpaDiarizationService.ValidateEmbeddings(vectors, embed.Clips.Length);
                await DiarizationWorkerProtocol.WriteAsync(embedResultPath, new SpeakerEmbeddingWorkerResponse(1, vectors.ToArray()));
                return 0;
            }
            if (args is not ["--diarize", var requestPath, var resultPath])
            {
                Console.Error.WriteLine("Usage: SceneQuill.Worker --diarize <local-request.json> <new-local-result.json> OR --install-models <local-model-directory>");
                return 2;
            }
            var request = await DiarizationWorkerProtocol.ReadAsync<DiarizationWorkerRequest>(requestPath);
            if (request.Version != DiarizationWorkerProtocol.Version)
                throw new InvalidDataException("Unsupported worker protocol.");
            await using var engine = new SherpaDiarizationService(request.Models, request.Matching);
            var result = request.Enrollment is { } enrollment
                ? await engine.EnrollAsync(request.Audio, request.Registry, enrollment)
                : await engine.DiarizeAsync(request.Audio, request.Registry);
            DiarizationWorkerProtocol.ValidateResult(result, request.Audio, request.Registry.Revision);
            await DiarizationWorkerProtocol.WriteAsync(resultPath, new DiarizationWorkerResponse(1, result));
            return 0;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Do not echo request contents, private paths, or native/provider error bodies.
            Console.Error.WriteLine(ex switch
            {
                FileNotFoundException => "A required local audio/model file is missing.",
                InvalidDataException => "Local audio, model checksum, registry, or worker payload validation failed.",
                DllNotFoundException or BadImageFormatException => "The Windows x64 native diarization runtime could not be loaded.",
                OperationCanceledException => "Local diarization was canceled.",
                _ => "Local diarization failed. Verify the model installation and bounded PCM16 request."
            });
            return 1;
        }
    }

    private static async Task<int> ServeSpeakersAsync()
    {
        AnalysisRequest? first = null;
        SherpaDiarizationService? engine = null;
        try
        {
            while (await Console.In.ReadLineAsync() is { } line)
            {
                var directory = System.Text.Json.JsonSerializer.Deserialize<string>(line)
                    ?? throw new InvalidDataException("Missing job directory.");
                var request = await DiarizationWorkerProtocol.ReadAsync<AnalysisRequest>(Path.Combine(directory, "request.json"));
                first ??= request;
                if (request.Version != DiarizationWorkerProtocol.Version || request.Models != first.Models || request.Matching != first.Matching)
                    throw new InvalidDataException("Incompatible analysis request.");
                engine ??= new(request.Models, request.Matching);
                var result = await engine.AnalyzeAsync(request.Audio, CancellationToken.None);
                await DiarizationWorkerProtocol.WriteAsync(Path.Combine(directory, "result.json"), result);
                Console.Write('1');
                Console.Out.Flush();
            }
            return 0;
        }
        finally
        {
            if (engine is not null) await engine.DisposeAsync();
        }
    }
}
