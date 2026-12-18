using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;
using SceneQuill.Audio;
using SceneQuill.Core;
using SceneQuill.Diarization;
using SceneQuill.Integrations;
using SceneQuill.Providers;
using SceneQuill.Storage;
using Core = SceneQuill.Core;

namespace SceneQuill.Application;

public sealed class AppController : IAppController
{
    private const string DiarizationProvider = "local-diarization";
    // Hosted route used when local Whisper is unsure; see docs/providers.md for how the threshold was chosen.
    private const string FallbackProviderId = "nvidia-parakeet-tdt-v3";
    private const double DefaultFallbackBelowConfidence = 0.85;
    private volatile string? fallbackSuspended;
    // Parakeet on this PC's NVIDIA GPU (CUDA build in a worker process), once the user accepts the one-time download.
    private volatile ParakeetGpuWorker? parakeetGpu;
    private volatile Task? localGpuStart, cpuParakeetSetup;
    private volatile string? localGpuStatus, localGpuSetupStatus, gpuOffer;
    private Task? whisperSetup;
    private volatile string? whisperSetupStatus;
    private volatile bool whisperSetupFailed;
    private Task? hardwareProbe;
    private volatile HardwareProfile? hardware;
    private const int LiveChunkMaxSeconds = 6;
    private const int LivePauseSplitAfterMilliseconds = 1500;
    // Re-cut phrases may run longer than live ones: there is no latency to keep low, and longer context recognizes better.
    private const int ResplitMaxChunkMilliseconds = 20_000;
    public const int DefaultPhrasePauseMilliseconds = 800, MinPhrasePauseMilliseconds = 200, MaxPhrasePauseMilliseconds = 3000;
    private volatile int phrasePauseMilliseconds = DefaultPhrasePauseMilliseconds;
    public int PhrasePauseMilliseconds
    {
        get => phrasePauseMilliseconds;
        set => phrasePauseMilliseconds = Math.Clamp(value, MinPhrasePauseMilliseconds, MaxPhrasePauseMilliseconds);
    }
    private readonly IAudioCaptureService capture;
    private readonly IMediaNormalizer media;
    private readonly IAudioPlaybackService playback;
    private readonly TimelinePlayer? timelinePlayer;
    private readonly NvidiaCredentialVault credentials = new();
    private readonly CancellationTokenSource shutdown = new();
    private readonly SemaphoreSlim captureGate = new(1, 1);
    private readonly SemaphoreSlim registryGate = new(1, 1);
    // Guards read-modify-write of the cross-session voice library. Lock order: registryGate, then voiceGate.
    private readonly object voiceGate = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> fillGates = new();
    private readonly ConcurrentDictionary<Guid, object> autoFillPending = new();
    private readonly ConcurrentDictionary<Guid, Task> backgroundTasks = new();
    public TimeSpan AutoFillDebounce { get; set; } = TimeSpan.FromMilliseconds(1500);
    private readonly WakeSignal wake = new();
    private readonly ConcurrentDictionary<Guid, Task> mediaTasks = new();
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> mediaCancellation = new();
    private readonly ConcurrentDictionary<Guid, CaptureFeed> captureFeeds = new();
    // Speakers named by their source (Discord users) per track, and how many of their lines their voice was last learned from.
    private readonly ConcurrentDictionary<(Guid Session, Guid Track, string Speaker), int> namedVoiceProgress = new();
    private static readonly int[] NamedVoiceSteps = [3, 10, 30];
    private readonly Dictionary<string, ITranscriptionProvider> providerCache = new();
    private readonly System.Diagnostics.Stopwatch recordingClock = new();
    // A continued recording starts at this point of its session's timeline.
    private long recordingOffsetTicks;
    private (string State, string? Error)? recordingRestoreState;
    private const long PartGapTicks = 2 * TimeSpan.TicksPerSecond;
    private readonly object settingsGate = new();
    private readonly object setupGate = new();
    private Task? modelSetup;
    private volatile string? setupStatus;
    private readonly FileStream libraryLock;
    private readonly string modelDirectory;
    private readonly string settingsPath;
    private readonly string credentialPath;
    private readonly Func<string, ITranscriptionProvider>? providerOverride;
    private readonly Func<IDiarizationService>? diarizationOverride;
    // Speech recognition and speaker analysis run in independent lanes so text is never queued behind speaker work.
    private readonly JobLane speechLane = new();
    private readonly JobLane[] speakerLanes = [new(), new(), new(), new()];
    private IEnumerable<JobLane> AllLanes => speakerLanes.Prepend(speechLane);
    private readonly SpeakerBudget speakerBudget = new();
    private readonly SpeakerAnalysisCache analysisCache = new();
    private readonly Task scheduler, speakerScheduler;
    private Guid? microphoneTrackId;
    private volatile LocalSettings settings;
    private bool captureFaulted;
    private volatile bool stopping;
    private readonly object jobGate = new();
    private Guid? recordingSessionId;
    private bool disposed;
    private double outputLevel, microphoneLevel;
    public LibraryStore Store { get; }
    public bool IsRecording => RecordingSessionId is not null;
    public event Action? RecordingEnded;
    public Guid? RecordingSessionId
    {
        get { lock (jobGate) return recordingSessionId; }
        private set
        {
            lock (jobGate) recordingSessionId = value;
            if (value == null) RecordingEnded?.Invoke();
        }
    }
    public bool HasNvidiaKey { get; private set; }
    public bool DiarizationModelsReady
    {
        get
        {
            var paths = DiarizationModelPaths.InDirectory(modelDirectory);
            return diarizationOverride is not null ||
                   (File.Exists(paths.SegmentationModelPath) && File.Exists(paths.EmbeddingModelPath));
        }
    }
    public IReadOnlyList<ProviderOption> Providers { get; } = new ProviderOption[]
        {
            new(SherpaParakeetProvider.ProviderId,
                "Parakeet TDT v3 · Local", false, "Word timestamps"),
            new("local-whisper",
                "Whisper large-v3-turbo · Local", false, "Segment timestamps")
        }
        .Concat(NvidiaModelCatalog.All.Select(model => new ProviderOption(model.Id,
            $"{model.DisplayName.Replace("Hosted ", "")} · Cloud (NVIDIA)", true,
            model.VerifiedWordTiming ? "Word timestamps when returned" : "Coarse audio-chunk timestamps")))
        .ToArray();
    public event Action<AppNotification>? Notification;
    public event Action<CaptureMeter>? LevelsChanged;
    public event Action<Guid>? TranscriptChanged;

    public AppController(string rootDirectory, IAudioCaptureService? capture = null,
        IMediaNormalizer? media = null, IAudioPlaybackService? playback = null,
        Func<string, ITranscriptionProvider>? providerFactory = null,
        Func<IDiarizationService>? diarizationFactory = null)
    {
        var root = Path.GetFullPath(rootDirectory);
        Directory.CreateDirectory(root);
        try
        {
            libraryLock = new(Path.Combine(root, "library.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException error) when (
            (OperatingSystem.IsWindows() && (error.HResult & 0xFFFF) is 32 or 33) ||
            (OperatingSystem.IsLinux() && (error.HResult & 0xFFFF) == 11))
        {
            throw new LibraryInUseException(error);
        }
        Store = new(root);
        Store.RecoverInterruptedJobs();
        settingsPath = Path.Combine(root, "preferences.json");
        credentialPath = Path.Combine(root, "nvidia.dpapi");
        if (File.Exists(settingsPath) && new FileInfo(settingsPath).Length > 16_384)
            throw new InvalidDataException("The local preferences file exceeds its size limit.");
        settings = File.Exists(settingsPath)
            ? JsonSerializer.Deserialize<LocalSettings>(File.ReadAllText(settingsPath))
              ?? throw new InvalidDataException("The local preferences file is invalid.")
            : new(null);
        var checkout = FindCheckout();
        // Dev-only: AUDIOTRANSCRIBER_DEV_MODELS lets every source checkout share one model folder (docs/cleanup.md).
        var sharedModels = Environment.GetEnvironmentVariable("AUDIOTRANSCRIBER_DEV_MODELS");
        modelDirectory = checkout is null ? Path.Combine(root, "models", "diarization")
            : Path.Combine(string.IsNullOrWhiteSpace(sharedModels) ? Path.Combine(checkout, ".models")
                : Path.GetFullPath(sharedModels), "diarization");
        if (settings.WhisperModelPath is null || !File.Exists(settings.WhisperModelPath))
        {
            var installed = LocalWhisperModelCatalog.All.OrderByDescending(model => model.Bytes)
                .Select(model => Path.Combine(WhisperModelDirectory, model.FileName)).FirstOrDefault(File.Exists);
            if (installed is not null) settings = settings with { WhisperModelPath = installed };
        }
        if (File.Exists(credentialPath))
        {
            Task.Run(() => credentials.LoadForCurrentUserAsync(credentialPath)).GetAwaiter().GetResult();
            HasNvidiaKey = true;
        }
        this.capture = capture ?? new WasapiAudioCaptureService();
        this.media = media ?? new FfmpegMediaNormalizer();
        this.playback = playback ?? new AudioPlaybackService();
        if (playback is null)
        {
            timelinePlayer = new TimelinePlayer();
            timelinePlayer.PlaybackFailed += error => Notify("Playback failed: " + error.Message, true);
        }
        providerOverride = providerFactory;
        diarizationOverride = diarizationFactory;
        this.capture.ChunkSealed += OnNativeChunk;
        this.capture.Levels += OnLevels;
        this.capture.Fault += OnCaptureFault;
        if (this.playback is AudioPlaybackService player)
            player.PlaybackFailed += error => Notify("Playback failed: " + error.Message, true);
        scheduler = Task.Run(() => SchedulerAsync([speechLane], null, DiarizationProvider));
        speakerScheduler = Task.Run(() => SchedulerAsync(speakerLanes, DiarizationProvider, null));
        if (providerOverride is null) hardwareProbe = RecheckHardwareAsync();
    }

    /// <summary>Whether templates use an LLM on this PC (Ollama, LM Studio), so the plan keeps GPU memory for it.</summary>
    public bool LocalLlmExpected { get; set; } = false;

    /// <summary>What fits on this PC (null until the hardware check finishes).</summary>
    public HardwarePlan? HardwarePlan => hardware is { } profile ? HardwareAdvisor.Plan(profile, LocalLlmExpected, parakeetGpuSupported: OperatingSystem.IsWindows()) : null;

    public async Task<HardwarePlan?> RecheckHardwareAsync()
    {
        try { hardware = await Task.Run(() => HardwareProbe.ProbeAsync(shutdown.Token)); }
        catch (OperationCanceledException) { }
        return HardwarePlan;
    }

    /// <summary>Whisper runs on the GPU (Vulkan) unless the user or the recommended setup chose the CPU.</summary>
    public bool WhisperOnGpu => settings.WhisperUseGpu ?? HardwarePlan?.WhisperOnGpu ?? true;

    public void SetWhisperGpu(bool enabled)
    {
        var changed = WhisperOnGpu != enabled;
        UpdateSettings(current => current with { WhisperUseGpu = enabled });
        if (changed) CancelActiveJobs(lane => lane.Interruptible && lane.Job?.ProviderId == "local-whisper");
        Notify(enabled ? "Local Whisper uses the GPU (Vulkan) from its next chunk." : "Local Whisper uses the CPU from its next chunk.");
    }

    /// <summary>Selects an installed catalog Whisper model; false when it isn't downloaded yet.</summary>
    public bool SelectInstalledWhisperModel(string modelId)
    {
        var model = LocalWhisperModelCatalog.All.SingleOrDefault(item => item.Id == modelId);
        var path = model is null ? null : Path.Combine(WhisperModelDirectory, model.FileName);
        if (path is null || !File.Exists(path)) return false;
        if (!string.Equals(WhisperModelPath, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)) SetLocalWhisperModel(path);
        return true;
    }

    public IReadOnlyList<DeviceChoice> GetOutputDevices() => capture.GetOutputDevices()
        .Where(device => device.IsAvailable).OrderByDescending(device => device.IsDefault)
        .Select(device => new DeviceChoice(device.Id, device.Name)).ToArray();

    public IReadOnlyList<DeviceChoice> GetMicrophoneDevices() => capture.GetMicrophoneDevices()
        .Where(device => device.IsAvailable).OrderByDescending(device => device.IsDefault)
        .Select(device => new DeviceChoice(device.Id, device.Name)).ToArray();

    public void SetNvidiaKey(string key, bool remember)
    {
        credentials.SetMemoryOnly(key);
        HasNvidiaKey = true;
        fallbackSuspended = null;
        if (remember)
            Task.Run(() => credentials.SaveForCurrentUserAsync(credentialPath, true)).GetAwaiter().GetResult();
        else if (File.Exists(credentialPath)) File.Delete(credentialPath);
        Notify(remember ? "NVIDIA key protected for this Windows user." : "NVIDIA key held in memory only.");
    }

    public void ClearNvidiaKey()
    {
        credentials.Clear();
        HasNvidiaKey = false;
        if (File.Exists(credentialPath)) File.Delete(credentialPath);
        Notify("NVIDIA key cleared. Queued cloud work will require a key again.");
    }

    public void SetLocalWhisperModel(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Choose an existing local Whisper model.");
        UpdateSettings(current => current with { WhisperModelPath = Path.GetFullPath(path) });
        Store.ReleaseProviderJobs("local-whisper");
        wake.Release();
        Notify("Local Whisper model selected. Queued local transcription continues with it.");
    }

    public string? SetupStatus => setupStatus ?? whisperSetupStatus ?? localGpuSetupStatus;
    public string? LocalGpuStatus => localGpuStatus;
    public bool GpuParakeetActive => parakeetGpu is not null;
    public bool GpuParakeetInstalled => ParakeetGpuPackage.IsInstalled(Path.GetDirectoryName(modelDirectory)!);
    public bool ModelSetupRunning => modelSetup is { IsCompleted: false } || whisperSetup is { IsCompleted: false } || cpuParakeetSetup is { IsCompleted: false };
    public bool ParakeetModelReady => ParakeetModels.IsInstalled(ParakeetModelDirectory);
    private string ParakeetModelDirectory => Path.Combine(Path.GetDirectoryName(modelDirectory)!, "parakeet");

    /// <summary>Downloads the default speaker and Parakeet models when missing, then releases work that waited for them.</summary>
    public Task EnsureDefaultModelsAsync()
    {
        lock (setupGate)
        {
            if (modelSetup is { IsCompleted: false } running) return running;
            return modelSetup = Task.Run(SetupDefaultModelsAsync);
        }
    }

    public void RetryBlockedLocalWork()
    {
        if (WhisperModelPath is not null) Store.ReleaseProviderJobs("local-whisper");
        if (settings.UseGpuParakeet == true && GpuParakeetInstalled && parakeetGpu is null) StartLocalGpu();
        if (ParakeetModelReady || GpuParakeetActive || (settings.UseGpuParakeet == true && GpuParakeetInstalled))
            Store.ReleaseProviderJobs(SherpaParakeetProvider.ProviderId);
        if (DiarizationModelsReady) Store.ReleaseProviderJobs(DiarizationProvider);
        wake.Release();
    }

    public async Task InstallParakeetModelAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        await ParakeetModels.InstallAsync(ParakeetModelDirectory, progress, cancellationToken);
        progress?.Report("Parakeet TDT v3 (CPU) is installed and verified.");
        Store.ReleaseProviderJobs(SherpaParakeetProvider.ProviderId);
        wake.Release();
    }

    public async Task InstallGpuParakeetAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        var parent = Path.GetDirectoryName(modelDirectory)!;
        if (!ParakeetGpuPackage.IsInstalled(parent))
            await ParakeetGpuPackage.InstallAsync(parent, progress, cancellationToken);
        SetGpuParakeet(true);
        progress?.Report("Parakeet TDT v3 (NVIDIA GPU) is installed and enabled.");
    }

    private async Task SetupDefaultModelsAsync()
    {
        var token = shutdown.Token;
        try
        {
            if (!DiarizationModelsReady)
            {
                setupStatus = "Downloading the speaker-labeling models (33 MB)…";
                await DiarizationModels.InstallAsync(modelDirectory, null, token);
                Notify("Speaker-labeling models downloaded and verified.");
            }
            Store.ReleaseProviderJobs(DiarizationProvider);
            wake.Release();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { setupStatus = null; return; }
        catch (Exception error)
        {
            Notify("Speaker-labeling models could not be downloaded automatically (" + error.Message +
                "). Transcription still works; retry from Privacy / models.", error);
        }
        // When the user already chose GPU Parakeet and its package is installed, start it directly instead of
        // downloading the 465 MiB CPU fallback model first. If GPU fails or the user switches back, CPU downloads on demand.
        if (!(settings.UseGpuParakeet == true && GpuParakeetInstalled))
            await EnsureCpuParakeetModelAsync(token);
        if (WhisperModelPath is not null) Store.ReleaseProviderJobs("local-whisper");
        StartLocalGpu();
    }

    private void StartCpuParakeetDownload()
    {
        if (providerOverride is not null || ParakeetModelReady) return;
        lock (setupGate)
        {
            if (cpuParakeetSetup is { IsCompleted: false }) return;
            cpuParakeetSetup = Task.Run(() => EnsureCpuParakeetModelAsync(shutdown.Token));
        }
    }

    private async Task EnsureCpuParakeetModelAsync(CancellationToken token)
    {
        try
        {
            if (!ParakeetModelReady)
            {
                setupStatus = $"Downloading the Parakeet CPU transcription model ({ParakeetModels.ArchiveBytes / 1_048_576:N0} MiB)…";
                await ParakeetModels.InstallAsync(ParakeetModelDirectory, new InlineProgress<string>(message => setupStatus =
                    message + " Recording works now; queued audio is transcribed as soon as it finishes."), token);
                Notify("Parakeet TDT v3 (CPU) downloaded and verified. Queued audio is being transcribed.");
            }
            Store.ReleaseProviderJobs(SherpaParakeetProvider.ProviderId);
            wake.Release();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            Notify("The Parakeet CPU model could not be downloaded automatically (" + error.Message +
                "). Recording still works; install it from Privacy / models, or choose Local Whisper.", error);
        }
        finally { setupStatus = null; }
    }

    /// <summary>Whisper is optional now: its model downloads the first time a Whisper session needs it.</summary>
    private bool StartWhisperDownload()
    {
        if (providerOverride is not null || WhisperModelPath is not null) return false;
        lock (setupGate)
        {
            if (whisperSetup is { IsCompleted: false }) return true;
            if (whisperSetupFailed) return false;
            whisperSetup = Task.Run(async () =>
            {
                var token = shutdown.Token;
                var model = LocalWhisperModelCatalog.All.FirstOrDefault(item => item.Id == HardwarePlan?.WhisperModelId)
                            ?? LocalWhisperModelCatalog.Recommended;
                var totalMiB = model.Bytes / 1048576;
                try
                {
                    whisperSetupStatus = $"Downloading the Whisper transcription model ({totalMiB:N0} MiB)…";
                    var path = await VerifiedModelDownload.InstallWhisperAsync(model, WhisperModelDirectory, true,
                        new InlineProgress<long>(bytes => whisperSetupStatus =
                            $"Downloading the Whisper transcription model: {bytes * 100 / model.Bytes}% ({bytes / 1048576:N0} / {totalMiB:N0} MiB). " +
                            "Queued Whisper audio is transcribed as soon as it finishes."), token);
                    if (WhisperModelPath is null) UpdateSettings(current => current with { WhisperModelPath = path });
                    Notify($"Whisper {model.Id} downloaded and verified. Queued Whisper audio is being transcribed.");
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                catch (Exception error)
                {
                    whisperSetupFailed = true;
                    Notify("The Whisper model could not be downloaded automatically (" + error.Message +
                        "). Install it from Privacy / models; queued Whisper audio is transcribed afterward.", error);
                }
                finally { whisperSetupStatus = null; }
                Store.ReleaseProviderJobs("local-whisper");
                wake.Release();
            });
            return true;
        }
    }

    private void StartLocalGpu()
    {
        lock (setupGate)
        {
            if (localGpuStart is { IsCompleted: false } || parakeetGpu is not null) return;
            localGpuStart = Task.Run(() => StartLocalGpuAsync(shutdown.Token));
        }
    }

    /// <summary>A pending one-time question: this PC can run Parakeet on its NVIDIA GPU after a large download.</summary>
    public string? GpuOffer => gpuOffer;
    public bool? GpuParakeetEnabled => settings.UseGpuParakeet;

    /// <summary>Records the user's answer to the GPU offer (or a later change in Privacy / models).</summary>
    public void SetGpuParakeet(bool enabled)
    {
        UpdateSettings(current => current with { UseGpuParakeet = enabled });
        gpuOffer = null;
        if (enabled) { StartLocalGpu(); return; }
        ParakeetGpuWorker? running;
        lock (setupGate) running = Interlocked.Exchange(ref parakeetGpu, null);
        if (running is not null) _ = running.DisposeAsync().AsTask();
        localGpuStatus = "Parakeet uses the CPU (you chose not to use the GPU; change it here any time).";
        StartCpuParakeetDownload();
    }

    /// <summary>
    /// Checks this PC for an NVIDIA GPU that can run Parakeet with CUDA 12. After a one-time consent (large NVIDIA download),
    /// it installs the pinned GPU runtime, starts the GPU worker, and Parakeet decodes there; any failure keeps the CPU model.
    /// </summary>
    private async Task StartLocalGpuAsync(CancellationToken token)
    {
        if (providerOverride is not null) return;
        if (!OperatingSystem.IsWindows())
        {
            localGpuStatus = "GPU Parakeet is available on Windows only for now; Parakeet runs on the CPU.";
            return;
        }
        try
        {
            var gpus = await GpuProbe.QueryNvidiaGpusAsync(token);
            if (GpuProbe.SelectCudaGpu(gpus) is not { } gpu)
            {
                localGpuStatus = GpuProbe.DescribeUnsupported(gpus) + " Parakeet runs on the CPU.";
                return;
            }
            var parent = Path.GetDirectoryName(modelDirectory)!;
            if (settings.UseGpuParakeet is null)
            {
                if (hardwareProbe is { } probing) await probing;
                if (HardwarePlan is { ParakeetOnGpu: false } plan)
                {
                    localGpuStatus = $"{gpu.Name} can run Parakeet, but the recommended setup keeps it on the CPU: {plan.ParakeetReason} " +
                                     "Use the button here to switch anyway.";
                    return;
                }
                gpuOffer = $"{gpu.Name} ({gpu.MemoryMiB / 1024.0:0.#} GB)";
                localGpuStatus = $"{gpuOffer} can run Parakeet. Waiting for your choice; Parakeet uses the CPU meanwhile.";
                return;
            }
            if (settings.UseGpuParakeet == false)
            {
                localGpuStatus = $"{gpu.Name} can run Parakeet, but you chose the CPU. Use the button here to switch.";
                return;
            }
            if (!ParakeetGpuPackage.IsInstalled(parent))
            {
                localGpuStatus = localGpuSetupStatus = "Downloading the GPU runtime for Parakeet…";
                await ParakeetGpuPackage.InstallAsync(parent, new InlineProgress<string>(message =>
                    localGpuStatus = localGpuSetupStatus = message + " Transcription keeps working on the CPU meanwhile."), token);
            }
            localGpuStatus = localGpuSetupStatus = $"Loading Parakeet onto {gpu.Name}…";
            var (worker, host) = FindWorker();
            var started = new ParakeetGpuWorker(worker, host, parent, gpu.Index);
            try { await started.StartAsync(TimeSpan.FromMinutes(5), token); }
            catch { await started.DisposeAsync(); throw; }
            lock (setupGate)
            {
                if (settings.UseGpuParakeet == true && !stopping && !token.IsCancellationRequested)
                {
                    parakeetGpu = started;
                    localGpuStatus = $"Parakeet is running on {gpu.Name} (loaded in {started.LoadMilliseconds / 1000.0:0.0} s). No audio leaves this PC.";
                }
            }
            if (parakeetGpu != started) { await started.DisposeAsync(); return; }
            Store.ReleaseProviderJobs(SherpaParakeetProvider.ProviderId);
            wake.Release();
            Notify(localGpuStatus);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) when (error is InvalidOperationException or TimeoutException or IOException or InvalidDataException or
            HttpRequestException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or ArgumentException)
        {
            localGpuStatus = "Parakeet could not start on the GPU (" + error.Message + "). The CPU model is used instead.";
            Notify(localGpuStatus, error);
            StartCpuParakeetDownload();
        }
        finally { localGpuSetupStatus = null; }
    }

    private void OnGpuFailed(ParakeetGpuWorker failed, string reason)
    {
        if (Interlocked.CompareExchange(ref parakeetGpu, null, failed) != failed) return;
        _ = failed.DisposeAsync().AsTask();
        localGpuStatus = "Parakeet stopped working on the GPU (" + reason + "). The CPU model is used until the app restarts.";
        Notify(localGpuStatus, true);
        StartCpuParakeetDownload();
    }

    private sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }

    public string? WhisperModelPath => settings.WhisperModelPath is { } path && File.Exists(path) ? path : null;
    private string WhisperModelDirectory => Path.Combine(Path.GetDirectoryName(modelDirectory)!, "whisper");

    public Task InstallRecommendedWhisperModelAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
        InstallWhisperModelAsync(LocalWhisperModelCatalog.Recommended.Id, progress, cancellationToken);

    public async Task InstallWhisperModelAsync(string modelId, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        var model = LocalWhisperModelCatalog.All.SingleOrDefault(item => item.Id == modelId)
            ?? throw new ArgumentException("Unknown Whisper model. Choose one of: " + string.Join(", ", LocalWhisperModelCatalog.All.Select(item => item.Id)));
        var path = await VerifiedModelDownload.InstallWhisperAsync(model, WhisperModelDirectory, true,
            new Progress<long>(bytes => progress?.Report($"Downloading {model.FileName}: {bytes * 100 / model.Bytes}% ({bytes / 1048576:N0} / {model.Bytes / 1048576:N0} MiB)")),
            cancellationToken);
        SetLocalWhisperModel(path);
        whisperSetupFailed = false;
        progress?.Report($"{model.FileName} installed, verified, and selected.");
    }

    public async Task InstallDiarizationModelsAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        await DiarizationModels.InstallAsync(modelDirectory,
            new Progress<long>(bytes => progress?.Report($"Downloading/verifying diarization artifact: {bytes:N0} bytes")), cancellationToken);
        progress?.Report("Segmentation and speaker embedding models are installed and hash-verified.");
        Store.ReleaseProviderJobs(DiarizationProvider);
        wake.Release();
        if (RecordingSessionId is { } active) ScheduleAutoFill(active);
        Notify("Speaker models are ready. Speaker analysis that was waiting for them continues automatically.");
    }

    public async Task<MediaProbeSummary> ProbeMediaAsync(string path, CancellationToken cancellationToken = default)
    {
        var probe = await media.ProbeAsync(path, cancellationToken);
        return new(probe.Path, probe.DurationSeconds ?? 0, probe.AudioStreams.Select(stream =>
            new MediaStreamChoice(stream.Index,
                $"Stream {stream.Index}: {stream.Codec}, {stream.Format?.SampleRate} Hz, {stream.Format?.Channels} channel(s)")).ToArray());
    }

    public async Task<StoredSession> StartRecordingAsync(string name, string outputDeviceId, string? microphoneDeviceId,
        string providerId, string language, bool cloudConsent, bool reduceEcho = true, CancellationToken cancellationToken = default)
    {
        await captureGate.WaitAsync(cancellationToken);
        try
        {
            if (IsRecording) throw new InvalidOperationException("Stop the current recording before starting another.");
            RequireProvider(providerId);
            var session = Store.CreateSession(name, providerId, language);
            Store.SetConsent(session.Id, cloudConsent);
            AppLog.Info($"Starting recording {session.Id} (provider {providerId}, language {language}, microphone {microphoneDeviceId is not null}, echo reduction {reduceEcho}, cloud consent {cloudConsent}).");
            return await StartCaptureAsync(session, outputDeviceId, microphoneDeviceId, reduceEcho, 0, 1, cancellationToken);
        }
        finally { captureGate.Release(); }
    }

    /// <summary>
    /// Records more audio into an existing session: new tracks start just after its current end, so earlier audio,
    /// transcript and speakers stay and the new text follows them. The session's own provider, language and consent apply.
    /// </summary>
    public async Task<StoredSession> ContinueRecordingAsync(Guid sessionId, string outputDeviceId, string? microphoneDeviceId,
        bool reduceEcho = true, CancellationToken cancellationToken = default)
    {
        await captureGate.WaitAsync(cancellationToken);
        try
        {
            if (IsRecording) throw new InvalidOperationException("Stop the current recording before starting another.");
            var session = Store.GetSession(sessionId);
            if (mediaTasks.ContainsKey(sessionId) || session.State is "Starting" or "Recording" or "Stopping" or "Importing")
                throw new InvalidOperationException($"\"{session.Name}\" is still importing or recovering audio. Wait for it to finish, then continue recording.");
            RequireProvider(session.ProviderId);
            var part = AudioParts(Store.GetTracks(sessionId)) + 1;
            return await StartCaptureAsync(session, outputDeviceId, microphoneDeviceId, reduceEcho, AppendStartTicks(session), part, cancellationToken);
        }
        finally { captureGate.Release(); }
    }

    private async Task<StoredSession> StartCaptureAsync(StoredSession session, string outputDeviceId, string? microphoneDeviceId,
        bool reduceEcho, long offsetTicks, int part, CancellationToken cancellationToken)
    {
        if (session.ProviderId == "local-whisper") StartWhisperDownload();
        var suffix = part > 1 ? $" (part {part})" : "";
        var outputId = Guid.NewGuid();
        var external = ExternalAudioSources.TryGet(outputDeviceId, out var source) ? source.Name : null;
        microphoneTrackId = microphoneDeviceId is null ? null : Guid.NewGuid();
        Store.AddTrack(new(outputId, session.Id, "Loopback", (external ?? "Windows output") + suffix, null, 0, null));
        if (microphoneTrackId is { } mic)
            Store.AddTrack(new(mic, session.Id, "Microphone", "Local microphone" + suffix, null, 0,
                reduceEcho ? JsonSerializer.Serialize(new MicrophoneOptions(outputId)) : null));
        // A continued session that still has interrupted audio to recover keeps saying so after this part stops.
        var previous = offsetTicks > 0 && session.State is "Recoverable" ? (session.State, session.Error) : ((string, string?)?)null;
        Store.SetSessionState(session.Id, "Starting");
        RecordingSessionId = session.Id;
        recordingOffsetTicks = offsetTicks;
        recordingRestoreState = previous;
        captureFaulted = false;
        recordingClock.Restart();
        StartCaptureFeed(session, outputId);
        if (microphoneTrackId is { } microphone) StartCaptureFeed(session, microphone);
        try
        {
            // Short, pause-aligned chunks keep speech-to-text latency near one phrase instead of 30 seconds.
            await capture.StartAsync(new(session.Id, Path.Combine(session.Directory, "originals"), outputDeviceId,
                microphoneDeviceId, outputId, microphoneTrackId, ChunkDurationSeconds: LiveChunkMaxSeconds,
                PauseSplitAfterMilliseconds: LivePauseSplitAfterMilliseconds, SessionOffsetTicks: offsetTicks,
                PauseMilliseconds: PhrasePauseMilliseconds), cancellationToken);
            Store.SetSessionState(session.Id, "Recording");
            CancelActiveJobs(lane => lane.Interruptible && (lane.Session != session.Id ||
                (lane != speechLane && lane != speakerLanes[0])));
            wake.Release();
            Notify("Live recording has priority. Other sessions' queued transcription and speaker jobs resume when recording stops.");
            Notify((offsetTicks > 0 ? $"Continuing \"{session.Name}\" at {Clock(offsetTicks)}: recording" : "Recording") +
                (external is null ? " selected Windows output" : " " + external) +
                (microphoneDeviceId is null ? ". Local microphone is not captured." : " and a separate microphone track."));
        }
        catch
        {
            try { await capture.StopAsync(CancellationToken.None); }
            finally
            {
                recordingClock.Stop();
                foreach (var feed in captureFeeds.Values) feed.Signals.Writer.TryComplete();
                try { await Task.WhenAll(captureFeeds.Values.Select(feed => feed.Task)); }
                finally
                {
                    captureFeeds.Clear();
                    RecordingSessionId = null;
                    wake.Release();
                    if (offsetTicks > 0)
                        UpdateCaptureCheckpoint(() => Store.SetSessionState(session.Id, session.State, session.Error));
                    else
                    {
                        UpdateCaptureCheckpoint(() => Store.SetSessionDuration(session.Id, recordingClock.Elapsed.Ticks));
                        UpdateCaptureCheckpoint(() => Store.SetSessionState(session.Id, "Faulted",
                            "Capture could not start. Check the selected endpoint and Windows microphone permissions."));
                    }
                }
            }
            throw;
        }
        return Store.GetSession(session.Id);
    }

    // Separate recordings in one session (the first recording, each continuation, each merged-in import).
    private static int AudioParts(IEnumerable<StoredTrack> tracks) => tracks.Count(track => track.Kind is "Loopback" or "Imported");

    private static string Clock(long ticks)
    {
        var time = TimeSpan.FromTicks(ticks);
        return $"{(long)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}";
    }

    // Where appended audio starts: just after everything the session already holds, with a short gap between parts.
    private long AppendStartTicks(StoredSession session)
    {
        var end = Math.Max(session.DurationTicks, Store.GetLastSegmentEndTicks(session.Id));
        foreach (var track in Store.GetTracks(session.Id))
        foreach (var manifest in Store.GetArchiveManifests(track.Id))
            end = Math.Max(end, DeserializeNative(manifest).SessionEndTicks);
        return end > 0 ? checked(end + PartGapTicks) : 0;
    }

    public async Task StopRecordingAsync(CancellationToken cancellationToken = default)
    {
        await captureGate.WaitAsync(cancellationToken);
        try
        {
            if (RecordingSessionId is not { } sessionId) return;
            UpdateCaptureCheckpoint(() => Store.SetSessionState(sessionId, "Stopping"));
            Notify("Stopping capture; flushing original audio and final normalization output.");
            try
            {
                try { await capture.StopAsync(CancellationToken.None); }
                catch (Exception error) when (IsOperational(error))
                {
                    captureFaulted = true;
                    Notify("Capture stop reported an error: " + error.Message, error);
                    throw;
                }
                finally
                {
                    recordingClock.Stop();
                    foreach (var feed in captureFeeds.Values) feed.Signals.Writer.TryComplete();
                    await Task.WhenAll(captureFeeds.Values.Select(feed => feed.Task));
                    UpdateCaptureCheckpoint(() => Store.SetSessionDuration(sessionId, recordingOffsetTicks + recordingClock.Elapsed.Ticks));
                    UpdateCaptureCheckpoint(() => Store.SetSessionState(sessionId,
                        captureFaulted ? "Recoverable" : recordingRestoreState?.State ?? "Recorded",
                        captureFaulted ? "Capture or indexing reported an error. Original chunks and gap diagnostics are retained." : recordingRestoreState?.Error));
                }
            }
            finally
            {
                captureFeeds.Clear();
                RecordingSessionId = null;
                microphoneTrackId = null;
                outputLevel = microphoneLevel = 0;
                LevelsChanged?.Invoke(new(0, 0));
            }
            wake.Release();
            Notify(captureFaulted ? "Capture stopped after errors. Review retained originals and recovery diagnostics."
                : "Recording stopped. Durable transcription jobs continue; Stop did not discard ASR responses.", captureFaulted);
        }
        finally { captureGate.Release(); }
    }

    public async Task<StoredSession> ImportAudioAsync(string name, string path, int streamIndex, string providerId,
        string language, bool cloudConsent, CancellationToken cancellationToken = default)
    {
        RequireProvider(providerId);
        if (providerId == "local-whisper") StartWhisperDownload();
        var session = Store.CreateSession(name, providerId, language);
        var track = new StoredTrack(Guid.NewGuid(), session.Id, "Imported", Path.GetFileName(path), null, streamIndex,
            JsonSerializer.Serialize(new MediaCheckpoint(Path.GetFullPath(path), streamIndex, null)));
        Store.AddTrack(track);
        Store.SetConsent(session.Id, cloudConsent);
        AppLog.Info($"Importing {Path.GetExtension(path)} audio into session {session.Id} (stream {streamIndex}, provider {providerId}, language {language}).");
        await RunMediaAsync(session, token => NormalizeImportedTrackAsync(session, track, token), cancellationToken);
        return Store.GetSession(session.Id);
    }

    public async Task<StoredSession> ImportVttAsync(string name, string path, string providerId, string language,
        CancellationToken cancellationToken = default)
    {
        var session = Store.CreateSession(name, providerId, language);
        try
        {
            var count = await TranscriptImports.ImportWebVttAsync(Store, session.Id, path, cancellationToken);
            Store.SetSessionState(session.Id, "Recorded");
            AppLog.Info($"Imported {count} WebVTT cues into new session {session.Id}.");
            Notify($"Imported {count:N0} timed WebVTT cues as a new session.");
        }
        catch
        {
            try
            {
                if (Store.DeleteSession(session.Id) is { } directory && Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
            catch (Exception error) when (IsOperational(error)) { }
            throw;
        }
        TranscriptChanged?.Invoke(session.Id);
        return Store.GetSession(session.Id);
    }

    public async Task DiarizeSessionAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!DiarizationModelsReady) throw new InvalidOperationException("Install the disclosed 33.49 MB local diarization models first.");
        if (Store.GetSession(sessionId).ProcessingState != "Running")
            throw new InvalidOperationException("Session processing is suspended. Resume it before running speaker analysis.");
        await Task.Run(() =>
        {
            QueueDiarization(sessionId);
            foreach (var track in Store.GetTracks(sessionId))
                foreach (var chunk in Store.GetChunks(track.Id))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    RefreshSpeakerAssignments(sessionId, track.Id, chunk.StartTicks,
                        chunk.StartTicks + chunk.SampleCount * TimeSpan.TicksPerSecond / 16000L);
                }
            Store.ResumeProviderJobs(sessionId, DiarizationProvider);
            // Re-run finished windows too: voice profiles learned since then (names, merges, labeled lines) can resolve old unknowns.
            RequeueSpeakerWindows(sessionId, onlyUnresolved: false);
        }, cancellationToken);
        wake.Release();
        Notify("Speaker analysis queued: every window is re-checked against the current voice profiles. Short turns and overlap can remain unknown.");
    }

    public StoredSpeaker GetOrCreateSpeaker(Guid sessionId, string name)
    {
        name = name?.Trim() ?? "";
        if (name.Length == 0) throw new ArgumentException("A speaker name is required.");
        return Store.GetSpeakers(sessionId).FirstOrDefault(speaker => SameName(speaker.Name, name))
            ?? Store.CreateSpeaker(sessionId, name);
    }

    public int SetMicrophoneSpeaker(Guid sessionId, string? name)
    {
        if (!Store.GetTracks(sessionId).Any(track => track.Kind == "Microphone"))
            throw new InvalidOperationException("This session has no microphone track, so there are no microphone lines to name.");
        if (string.IsNullOrWhiteSpace(name))
        {
            Store.SetMicrophoneSpeaker(sessionId, null);
            Notify("New microphone lines are no longer labeled automatically; existing lines keep their names.");
            return 0;
        }
        var speaker = GetOrCreateSpeaker(sessionId, name);
        var count = Store.SetMicrophoneSpeaker(sessionId, speaker.Id);
        TranscriptChanged?.Invoke(sessionId);
        Notify($"All {count:N0} microphone line(s) are now {speaker.Name.Trim()}; microphone lines transcribed later get this name too.");
        return count;
    }

    public void LabelTrackSpeech(Guid sessionId, Guid trackId, string name, long startTicks, long endTicks)
    {
        if (string.IsNullOrWhiteSpace(name) || endTicks <= startTicks) return;
        var speaker = GetOrCreateSpeaker(sessionId, name);
        var labeled = Store.AddSpeakerHint(trackId, startTicks, endTicks, speaker.Id);
        namedVoiceProgress.TryAdd((sessionId, trackId, speaker.Id), 0);
        if (labeled.Count > 0) TranscriptChanged?.Invoke(sessionId);
        LearnNamedVoices(sessionId);
    }

    // Learns each named speaker's voice print from their own lines once they have a few, then again as more arrive.
    private void LearnNamedVoices(Guid sessionId)
    {
        if (!DiarizationModelsReady) return;
        foreach (var key in namedVoiceProgress.Keys.Where(item => item.Session == sessionId))
        {
            var ids = Store.GetLabeledSegmentIds(key.Track, key.Speaker);
            var learned = namedVoiceProgress.GetValueOrDefault(key);
            var step = NamedVoiceSteps.LastOrDefault(value => ids.Count >= value);
            if (step <= learned || !namedVoiceProgress.TryUpdate(key, step, learned)) continue;
            if (Store.GetSpeakers(sessionId).FirstOrDefault(item => item.Id == key.Speaker) is not { } speaker ||
                !Guid.TryParse(speaker.Id, out var guid)) continue;
            var recent = ids.TakeLast(40).ToArray();
            StartBackground(token => LearnVoiceAsync(sessionId, speaker, guid, recent, token));
        }
    }

    public void AssignSpeaker(Guid sessionId, IReadOnlyCollection<string> segmentIds, string? speakerId)
    {
        ArgumentNullException.ThrowIfNull(segmentIds);
        if (segmentIds.Count == 0) return;        var speaker = speakerId is null ? null : Store.GetSpeakers(sessionId).FirstOrDefault(item => item.Id == speakerId)
            ?? throw new ArgumentException("Choose a speaker from this session.");
        Store.AssignSpeaker(sessionId, segmentIds, speakerId);
        TranscriptChanged?.Invoke(sessionId);
        if (speaker is not null && Guid.TryParse(speaker.Id, out var speakerGuid) && DiarizationModelsReady)
        {
            var ids = segmentIds.ToArray();
            StartBackground(token => LearnVoiceAsync(sessionId, speaker, speakerGuid, ids, token));
            ScheduleAutoFill(sessionId);
        }
    }

    public async Task<string> RenameSpeakerAsync(Guid sessionId, string speakerId, string name, CancellationToken cancellationToken = default)
    {
        name = name?.Trim() ?? "";
        if (name.Length == 0) throw new ArgumentException("A speaker name is required.");
        string keep;
        StoredSpeaker? existing;
        StoredVoice? remembered;
        await registryGate.WaitAsync(cancellationToken);
        try
        {
            var speakers = Store.GetSpeakers(sessionId);
            var source = speakers.FirstOrDefault(item => item.Id == speakerId) ?? throw new ArgumentException("Choose a speaker from this session.");
            existing = speakers.FirstOrDefault(item => item.Id != speakerId && SameName(item.Name, name));
            if (existing is null)
            {
                Store.RenameSpeaker(sessionId, speakerId, name);
                keep = speakerId;
            }
            else keep = MergeLocked(sessionId, source, existing);
            remembered = SyncVoiceLocked(sessionId, keep, renamed: true, force: false);
            if (remembered is not null) RecognizeVoicesLocked(sessionId, force: false);
        }
        finally { registryGate.Release(); }
        TranscriptChanged?.Invoke(sessionId);
        ScheduleAutoFill(sessionId);
        var memory = remembered is null ? "" : $" Remembered {remembered.Name}'s voice, so future recordings name them automatically.";
        if (existing is null)
        {
            if (memory.Length > 0) Notify(memory.Trim());
            return keep;
        }
        var requeued = RequeueSpeakerWindows(sessionId, onlyUnresolved: true);
        Notify($"Merged into \"{existing.Name.Trim()}\": their voice samples are combined, so future lines match either voice." + memory +
            (requeued > 0 ? $" Re-checking {requeued} window(s) that still have unknown speakers." : ""));
        return keep;
    }

    public bool RememberVoices => settings.RememberVoices != false;

    public void SetRememberVoices(bool enabled) => UpdateSettings(current => current with { RememberVoices = enabled });

    public IReadOnlyList<StoredVoice> GetVoiceLibrary() => Store.GetVoices();

    public async Task<IReadOnlyList<string>> RecognizeKnownVoicesAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        List<string> recognized;
        await registryGate.WaitAsync(cancellationToken);
        try { recognized = RecognizeVoicesLocked(sessionId, force: true); }
        finally { registryGate.Release(); }
        if (recognized.Count > 0) TranscriptChanged?.Invoke(sessionId);
        return recognized;
    }

    public void ForgetVoiceSource(Guid voiceId, Guid sessionId, string speakerId)
    {
        lock (voiceGate)
        {
            var voice = Store.GetVoices().FirstOrDefault(v => v.Id == voiceId)
                ?? throw new InvalidOperationException("This voice is no longer in the library.");
            var rest = voice.Samples.Where(s => s.SessionId != sessionId || s.SpeakerId != speakerId).ToArray();
            if (rest.Length == voice.Samples.Count) throw new InvalidOperationException("This voice source has already been removed.");
            if (rest.Length == 0) Store.DeleteVoice(voiceId);
            else Store.SaveVoice(voice with { Samples = rest, UpdatedUtc = DateTimeOffset.UtcNow });
            Store.SetSpeakerParticipant(sessionId, speakerId, ForgottenVoiceLink);
        }
    }

    public async Task<IReadOnlyList<string>> RememberAllSessionVoicesAsync(bool firstRunOnly = false, CancellationToken cancellationToken = default)
    {
        if (firstRunOnly && (settings.VoiceLibraryBackfilled == true || !RememberVoices)) return [];
        var remembered = new List<string>();
        // Oldest first, so each voice keeps the samples from its newest sessions.
        foreach (var session in Store.GetSessions(2000).Reverse())
        {
            await registryGate.WaitAsync(cancellationToken);
            try { RememberSessionVoicesLocked(session.Id, remembered); }
            catch (InvalidOperationException) { } // Deleted while the library was being read.
            finally { registryGate.Release(); }
        }
        if (firstRunOnly)
        {
            UpdateSettings(current => current with { VoiceLibraryBackfilled = true });
            if (remembered.Count > 0)
                Notify($"Voice library: remembered {string.Join(", ", remembered)} from speakers you named in earlier sessions.");
        }
        return remembered;
    }

    // Caller holds registryGate.
    private void RememberSessionVoicesLocked(Guid sessionId, List<string> remembered)
    {
        foreach (var speaker in Store.GetSpeakers(sessionId).Where(item => !IsAutomaticName(item.Name)))
            if (SyncVoiceLocked(sessionId, speaker.Id, renamed: false, force: true) is { } voice &&
                !remembered.Any(name => SameName(name, voice.Name)))
                remembered.Add(voice.Name);
    }

    public void RenameVoice(Guid voiceId, string name)
    {
        name = name?.Trim() ?? "";
        if (name.Length == 0) throw new ArgumentException("A voice name is required.");
        lock (voiceGate)
        {
            var voices = Store.GetVoices();
            var voice = voices.FirstOrDefault(item => item.Id == voiceId) ?? throw new ArgumentException("Choose a remembered voice.");
            var other = voices.FirstOrDefault(item => item.Id != voiceId && SameName(item.Name, name));
            if (other is null)
            {
                Store.SaveVoice(voice with { Name = name, UpdatedUtc = DateTimeOffset.UtcNow });
                return;
            }
            // Same name means same person: keep one voice with both sets of samples.
            var samples = other.Samples.Concat(voice.ModelId == other.ModelId ? voice.Samples : []).ToArray();
            Store.SaveVoice(other with { Samples = samples[Math.Max(0, samples.Length - VoiceLibrary.MaximumSamples)..], UpdatedUtc = DateTimeOffset.UtcNow });
            Store.DeleteVoice(voiceId, relinkTo: other.Id);
        }
    }

    public void ForgetVoice(Guid voiceId)
    {
        lock (voiceGate) Store.DeleteVoice(voiceId);
    }

    public int ForgetAllVoices()
    {
        lock (voiceGate) return Store.DeleteAllVoices();
    }

    private static string VoiceLink(Guid voiceId) => LibraryStore.VoiceLinkPrefix + voiceId.ToString("D");
    // Marks a speaker the user deliberately left unnamed, so the library never renames it.
    private const string ManualVoiceLink = LibraryStore.VoiceLinkPrefix + "manual";
    private const string ForgottenVoiceLink = LibraryStore.ForgottenVoiceLink;
    private const string PendingVoiceLink = LibraryStore.VoiceLinkPrefix + "pending";

    // Keeps the voice library in step with a name the user gave a session speaker. Caller holds registryGate.
    private StoredVoice? SyncVoiceLocked(Guid sessionId, string speakerId, bool renamed, bool force)
    {
        if (!force && !RememberVoices) return null;
        lock (voiceGate)
        {
            var speaker = Store.GetSpeakers(sessionId).FirstOrDefault(item => item.Id == speakerId);
            if (speaker is null) return null;
            if (!renamed && speaker.ParticipantId == ForgottenVoiceLink) return null;
            var name = speaker.Name.Trim();
            var automatic = IsAutomaticName(name);
            var now = DateTimeOffset.UtcNow;
            var voices = Store.GetVoices();
            bool Mine(StoredVoiceSample sample) => sample.SessionId == sessionId && sample.SpeakerId == speakerId;
            // Samples this speaker gave under another name belong to someone else now.
            foreach (var stale in voices.Where(voice => (automatic || !SameName(voice.Name, name)) && voice.Samples.Any(Mine)))
            {
                var rest = stale.Samples.Where(sample => !Mine(sample)).ToArray();
                if (rest.Length == 0) Store.DeleteVoice(stale.Id);
                else Store.SaveVoice(stale with { Samples = rest, UpdatedUtc = now });
            }
            if (automatic)
            {
                if (renamed) Store.SetSpeakerParticipant(sessionId, speakerId, ManualVoiceLink);
                return null;
            }
            var json = Store.GetSpeakerRegistry(sessionId);
            var print = json is null || !Guid.TryParse(speakerId, out var guid) ? null
                : VoiceLibrary.FromSession(CoreRegistrySerializer.Deserialize(json), guid);
            if (print is null)
            {
                if (renamed) Store.SetSpeakerParticipant(sessionId, speakerId, PendingVoiceLink);
                return null;
            }
            var existing = voices.FirstOrDefault(voice => SameName(voice.Name, name));
            return SaveVoiceSamplesLocked(sessionId, speakerId, name, print.Samples, existing, now);
        }
    }

    // Caller holds registryGate and voiceGate.
    private StoredVoice SaveVoiceSamplesLocked(Guid sessionId, string speakerId, string name,
        IReadOnlyList<float[]> printSamples, StoredVoice? existing, DateTimeOffset now)
    {
        bool Mine(StoredVoiceSample sample) => sample.SessionId == sessionId && sample.SpeakerId == speakerId;
        var samples = existing is null || existing.ModelId != DiarizationModels.EmbeddingSha256 ? []
            : existing.Samples.Where(sample => !Mine(sample)).ToList();
        samples.AddRange(VoiceLibrary.SelectSamples(printSamples).Select(values => new StoredVoiceSample(sessionId, speakerId, values)));
        var voice = new StoredVoice(existing?.Id ?? Guid.NewGuid(), existing?.Name ?? name, DiarizationModels.EmbeddingSha256,
            samples[Math.Max(0, samples.Count - VoiceLibrary.MaximumSamples)..], existing?.CreatedUtc ?? now, now);
        Store.SaveVoice(voice);
        Store.SetSpeakerParticipant(sessionId, speakerId, VoiceLink(voice.Id));
        return voice;
    }

    // Names this session's still-unnamed speakers whose voice matches a remembered one, using stored embeddings only.
    // Caller holds registryGate.
    private List<string> RecognizeVoicesLocked(Guid sessionId, bool force)
    {
        var recognized = new List<string>();
        if (!force && !RememberVoices) return recognized;
        if (!Store.GetSpeakers(sessionId).Any(item => IsAutomaticName(item.Name) && item.ParticipantId is null)) return recognized;
        lock (voiceGate)
        {
            var voices = Store.GetVoices().Where(voice => voice.ModelId == DiarizationModels.EmbeddingSha256)
                .Select(voice => (Voice: voice, Print: VoiceLibrary.FromSamples(voice.Samples.Select(sample => sample.Values))))
                .Where(item => item.Print is not null).ToArray();
            if (voices.Length == 0) return recognized;
            var prints = voices.Select(item => item.Print!).ToArray();
            var json = Store.GetSpeakerRegistry(sessionId);
            if (json is null) return recognized;
            var registry = CoreRegistrySerializer.Deserialize(json);
            foreach (var candidate in Store.GetSpeakers(sessionId).Where(item => IsAutomaticName(item.Name) && item.ParticipantId is null))
            {
                var current = Store.GetSpeakers(sessionId);
                if (!current.Any(item => item.Id == candidate.Id) || !Guid.TryParse(candidate.Id, out var guid)) continue;
                if (VoiceLibrary.EvidenceSeconds(registry, guid) < VoiceLibrary.MinimumEvidenceSeconds ||
                    VoiceLibrary.FromSession(registry, guid) is not { } print || VoiceLibrary.BestMatch(print, prints, out _) is not { } index) continue;
                var voice = voices[index].Voice;
                var named = current.FirstOrDefault(item => item.Id != candidate.Id && SameName(item.Name, voice.Name));
                if (named?.ParticipantId == ForgottenVoiceLink) continue;
                string keep;
                if (named is null)
                {
                    Store.RenameSpeaker(sessionId, candidate.Id, voice.Name);
                    keep = candidate.Id;
                }
                else
                {
                    keep = MergeLocked(sessionId, candidate, named);
                    registry = CoreRegistrySerializer.Deserialize(Store.GetSpeakerRegistry(sessionId)!);
                }
                Store.SetSpeakerParticipant(sessionId, keep, VoiceLink(voice.Id));
                if (!recognized.Contains(voice.Name)) recognized.Add(voice.Name);
            }
        }
        return recognized;
    }

    // Same name means same person: fold both voice profiles together so future lines match either one.
    // Keeps the existing speaker's name; keeps whichever ID has a voice profile. Caller holds registryGate.
    private string MergeLocked(Guid sessionId, StoredSpeaker source, StoredSpeaker existing)
    {
        var json = Store.GetSpeakerRegistry(sessionId);
        var registry = json is null ? null : CoreRegistrySerializer.Deserialize(json);
        bool HasProfile(string id) => registry is not null && Guid.TryParse(id, out var guid) &&
            registry.Speakers.Any(entry => entry.Identity.Id == guid && entry.Identity.MergedIntoId is null);
        var (keep, drop) = HasProfile(existing.Id) || !HasProfile(source.Id) ? (existing.Id, source.Id) : (source.Id, existing.Id);
        string? updated = null;
        if (HasProfile(drop))
        {
            var into = Guid.Parse(keep);
            var from = Guid.Parse(drop);
            updated = CoreRegistrySerializer.Serialize(registry! with
            {
                Revision = registry.Revision + 1,
                Speakers = registry.Speakers.Select(entry => entry.Identity.Id == from
                    ? entry with { Identity = entry.Identity with { MergedIntoId = into } } : entry).ToImmutableArray()
            });
        }
        Store.MergeSpeakers(sessionId, drop, keep, existing.Name.Trim(), updated);
        return keep;
    }

    private static bool IsAutomaticName(string name) =>
        System.Text.RegularExpressions.Regex.IsMatch(name.Trim(), @"^Speaker \d+$");

    private const int VoiceClipMinSamples = 16000, VoiceClipMaxSamples = 10 * 16000;
    private const int VoiceBatchClips = 300, VoiceBatchSamples = 20 * 60 * 16000;
    // A line takes the closest labeled speaker only when it clearly sounds like them and clearly not like the next best.
    private const double VoiceMatchThreshold = 0.45, VoiceSoloThreshold = 0.55, VoiceMatchMargin = 0.05;
    // Up to this many unclear lines, all within this span, between two lines of one speaker take that speaker.
    private const int VoiceBridgeRows = 3;
    private static readonly long VoiceBridgeTicks = 30 * TimeSpan.TicksPerSecond;

    private const string VoiceCandidatePrefix = "voice:";

    private void ScheduleAutoFill(Guid sessionId)
    {
        if (disposed || shutdown.IsCancellationRequested || !DiarizationModelsReady) return;
        var next = new object();
        autoFillPending[sessionId] = next;
        var delay = AutoFillDebounce;
        StartBackground(async pendingToken =>
        {
            try
            {
                if (delay > TimeSpan.Zero) await Task.Delay(delay, pendingToken);
                if (pendingToken.IsCancellationRequested || !autoFillPending.TryGetValue(sessionId, out var latest) ||
                    !ReferenceEquals(latest, next)) return;
                await FillSpeakersCoreAsync(sessionId, manual: false, progress: null, pendingToken, next);
            }
            catch (OperationCanceledException) { }
            catch (KeyNotFoundException) { }
            catch (Exception error) when (IsOperational(error))
            {
                AppLog.Info($"Automatic speaker fill skipped for session {sessionId}: {error.Message}");
            }
            finally
            {
                autoFillPending.TryRemove(new KeyValuePair<Guid, object>(sessionId, next));
            }
        });
    }

    /// <summary>
    /// Uses every line the user labeled (plus remembered voices from the voice library when enabled) as voice samples,
    /// then gives each other line the speaker whose samples it sounds closest to. Lines the user labeled are never
    /// changed; unclear lines keep their label. Tracks are matched by kind, so microphone lines are only filled when
    /// some microphone line is labeled.
    /// </summary>
    public async Task<SpeakerFillSummary> FillSpeakersFromLabelsAsync(Guid sessionId, IProgress<string>? progress = null,
        CancellationToken cancellationToken = default) =>
        (await FillSpeakersCoreAsync(sessionId, manual: true, progress, cancellationToken))!;

    private async Task<SpeakerFillSummary?> FillSpeakersCoreAsync(Guid sessionId, bool manual, IProgress<string>? progress,
        CancellationToken cancellationToken, object? generation = null)
    {
        bool Superseded() => !manual && (!autoFillPending.TryGetValue(sessionId, out var current) || current != generation);
        if (!DiarizationModelsReady)
        {
            if (manual)
                throw new InvalidOperationException("The speaker models aren't installed yet. They download automatically; you can also install them from Privacy / models.");
            return null;
        }
        var gate = fillGates.GetOrAdd(sessionId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (Superseded()) return null;
            var session = Store.GetSession(sessionId);
            if (!manual && session.ProcessingState != "Running") return null;
            var kinds = Store.GetTracks(sessionId).ToDictionary(track => track.Id, track => track.Kind);
            var rows = await Task.Run(() => Store.EnumerateTranscript(sessionId)
                .Where(row => kinds.GetValueOrDefault(row.TrackId) is "Loopback" or "Microphone" or "Imported" &&
                              !row.Provenance.StartsWith("WebVTT ", StringComparison.Ordinal)).ToArray(), cancellationToken);
            var labeled = rows.Where(row => row.ManualSpeaker && row.SpeakerId is not null).ToArray();
            (StoredVoice Voice, VoiceLibrary.Print Print)[] rememberedVoices = [];
            if (RememberVoices)
            {
                lock (voiceGate)
                {
                    rememberedVoices = Store.GetVoices()
                        .Where(voice => voice.ModelId == DiarizationModels.EmbeddingSha256)
                        .Select(voice => (Voice: voice, Print: VoiceLibrary.FromSamples(voice.Samples.Select(sample => sample.Values))))
                        .Where(item => item.Print is not null)
                        .Select(item => (item.Voice, item.Print!))
                        .ToArray();
                }
            }
            if (labeled.Length == 0 && rememberedVoices.Length == 0)
            {
                if (manual)
                    throw new InvalidOperationException("Set the speaker on a few lines first (right-click a line → Set speaker). " +
                        "Those lines are the voice samples the rest of the recording is matched to.");
                return null;
            }
            var eligibleKinds = labeled.Select(row => kinds[row.TrackId]).ToHashSet();
            if (rememberedVoices.Length > 0)
            {
                eligibleKinds.Add("Loopback");
                eligibleKinds.Add("Imported");
            }
            var targets = rows.Where(row => eligibleKinds.Contains(kinds[row.TrackId]) && !(row.ManualSpeaker && row.SpeakerId is null) &&
                                            SampleSpan(row) >= VoiceClipMinSamples).ToArray();
            if (targets.Length == 0)
            {
                if (!manual) return null;
                if (labeled.Length > 0)
                    throw new InvalidOperationException("The lines you labeled are too short to learn voices from. Label a few longer lines " +
                        "(at least a second of speech each) and try again.");
                return new(0, 0, 0, 0, 0, null, []);
            }
            var vectors = await EmbedRowsAsync(session, targets, progress, cancellationToken);

            var manualExamples = labeled.Where(row => vectors.GetValueOrDefault(row.Id) is not null).GroupBy(row => kinds[row.TrackId])
                .ToDictionary(kind => kind.Key, kind => kind.GroupBy(row => row.SpeakerId!)
                    .ToDictionary(speaker => speaker.Key, speaker => speaker.Select(row => vectors[row.Id]!).ToArray(), StringComparer.Ordinal));
            var sessionSpeakersById = Store.GetSpeakers(sessionId).ToDictionary(item => item.Id);
            var examples = new Dictionary<string, Dictionary<string, float[][]>>(StringComparer.Ordinal);
            foreach (var kind in eligibleKinds)
            {
                var group = manualExamples.TryGetValue(kind, out var existingGroup)
                    ? new Dictionary<string, float[][]>(existingGroup, StringComparer.Ordinal)
                    : new Dictionary<string, float[][]>(StringComparer.Ordinal);
                if (kind is "Loopback" or "Imported" && rememberedVoices.Length > 0)
                {
                    var manualNames = group.Keys
                        .Select(id => sessionSpeakersById.GetValueOrDefault(id)?.Name)
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .ToArray();
                    foreach (var (voice, print) in rememberedVoices)
                    {
                        if (manualNames.Any(name => SameName(name!, voice.Name))) continue;
                        group[VoiceCandidatePrefix + voice.Name] = print.Samples.ToArray();
                    }
                }
                if (group.Count > 0) examples[kind] = group;
            }
            if (examples.Count == 0)
            {
                if (manual)
                    throw new InvalidOperationException("The lines you labeled are too short to learn voices from. Label a few longer lines " +
                        "(at least a second of speech each) and try again.");
                return null;
            }

            // Leave-one-out: how often a labeled line, matched against the other labeled lines, lands on the speaker you chose.
            int evaluated = 0, agreed = 0;
            foreach (var row in labeled)
            {
                if (vectors.GetValueOrDefault(row.Id) is not { } vector || !manualExamples.TryGetValue(kinds[row.TrackId], out var group) || group.Count < 2) continue;
                evaluated++;
                if (PickVoice(vector, group, vector) == row.SpeakerId) agreed++;
            }

            var rawAssignments = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in rows)
                if (!row.ManualSpeaker && examples.TryGetValue(kinds[row.TrackId], out var group) &&
                    vectors.GetValueOrDefault(row.Id) is { } vector && PickVoice(vector, group, null) is { } speaker)
                    rawAssignments[row.Id] = speaker;

            if (Superseded()) return null;
            var voiceSpeakerIds = new Dictionary<string, string>(StringComparer.Ordinal);
            var assignments = new Dictionary<string, string>(rawAssignments.Count, StringComparer.Ordinal);
            foreach (var (rowId, candidate) in rawAssignments)
            {
                if (candidate.StartsWith(VoiceCandidatePrefix, StringComparison.Ordinal))
                {
                    var voiceName = candidate[VoiceCandidatePrefix.Length..];
                    if (!voiceSpeakerIds.TryGetValue(voiceName, out var speakerId))
                        voiceSpeakerIds[voiceName] = speakerId = GetOrCreateSpeaker(sessionId, voiceName).Id;
                    assignments[rowId] = speakerId;
                }
                else assignments[rowId] = candidate;
            }

            // Short unclear stretches between two lines of the same speaker on a track are that speaker too,
            // so their lines join into one passage instead of being split by a stray label.
            foreach (var track in rows.GroupBy(row => row.TrackId))
            {
                if (!examples.ContainsKey(kinds[track.Key])) continue;
                var ordered = track.OrderBy(row => row.StartTicks).ToArray();
                string? Known(TranscriptRow row) => row.ManualSpeaker ? row.SpeakerId : assignments.GetValueOrDefault(row.Id);
                bool Resolved(TranscriptRow row) => row.ManualSpeaker || assignments.ContainsKey(row.Id);
                for (var start = 1; start < ordered.Length - 1; start++)
                {
                    if (Resolved(ordered[start])) continue;
                    var end = start;
                    while (end + 1 < ordered.Length && !Resolved(ordered[end + 1])) end++;
                    var (before, after) = (ordered[start - 1], end + 1 < ordered.Length ? ordered[end + 1] : null);
                    if (after is not null && end - start < VoiceBridgeRows && Known(before) is { } speaker && Known(after) == speaker &&
                        after.StartTicks - before.EndTicks <= VoiceBridgeTicks)
                        for (var index = start; index <= end; index++) assignments[ordered[index].Id] = speaker;
                    start = end;
                }
            }

            if (Superseded()) return null;
            var changed = rows.Count(row => assignments.TryGetValue(row.Id, out var speaker) && speaker != row.SpeakerId);
            var candidates = rows.Count(row => !row.ManualSpeaker && examples.ContainsKey(kinds[row.TrackId]));
            if (manual || changed > 0)
                await Task.Run(() => Store.ApplyVoiceFill(sessionId, assignments.Select(pair => (pair.Key, pair.Value)).ToArray()), CancellationToken.None);
            if (RememberVoices && manualExamples.Count > 0)
            {
                await registryGate.WaitAsync(cancellationToken);
                try
                {
                    lock (voiceGate)
                    {
                        var now = DateTimeOffset.UtcNow;
                        var sessionSpeakers = Store.GetSpeakers(sessionId).ToDictionary(item => item.Id);
                        var perSpeakerVectors = new Dictionary<string, List<float[]>>(StringComparer.Ordinal);
                        foreach (var group in manualExamples.Values)
                            foreach (var (speakerId, vecs) in group)
                            {
                                if (!perSpeakerVectors.TryGetValue(speakerId, out var list)) perSpeakerVectors[speakerId] = list = [];
                                list.AddRange(vecs);
                            }
                        foreach (var (speakerId, vecs) in perSpeakerVectors)
                        {
                            if (!sessionSpeakers.TryGetValue(speakerId, out var sp) || sp.ParticipantId == ForgottenVoiceLink) continue;
                            var spName = sp.Name.Trim();
                            if (IsAutomaticName(spName) || VoiceLibrary.FromSamples(vecs) is not { } print) continue;
                            var existing = Store.GetVoices().FirstOrDefault(voice => SameName(voice.Name, spName));
                            SaveVoiceSamplesLocked(sessionId, speakerId, spName, print.Samples, existing, now);
                        }
                    }
                    RecognizeVoicesLocked(sessionId, force: false);
                }
                finally { registryGate.Release(); }
            }
            if (manual || changed > 0) TranscriptChanged?.Invoke(sessionId);
            var names = Store.GetSpeakers(sessionId).ToDictionary(speaker => speaker.Id, speaker => speaker.Name.Trim());
            var perSpeaker = assignments.Values.GroupBy(id => id).OrderByDescending(group => group.Count())
                .Select(group => (names.GetValueOrDefault(group.Key, "Unknown"), group.Count())).ToArray();
            var skipped = rows.Count(row => !row.ManualSpeaker && !examples.ContainsKey(kinds[row.TrackId]));
            var summary = new SpeakerFillSummary(labeled.Length, assignments.Count, changed, candidates - assignments.Count, skipped,
                evaluated >= 5 ? (int)Math.Round(100.0 * agreed / evaluated) : null, perSpeaker);
            if (manual)
            {
                Notify($"Matched {summary.Filled:N0} line(s) by voice ({summary.Changed:N0} changed)" +
                    (perSpeaker.Length > 0 ? ": " + string.Join(", ", perSpeaker.Take(6).Select(item => $"{item.Item1} {item.Item2:N0}")) : "") + "." +
                    (summary.Unmatched > 0 ? $" {summary.Unmatched:N0} unclear line(s) kept their label; labeling a few of them teaches more voices." : "") +
                    (summary.AgreementPercent is { } agreement ? $" Check: your labeled lines matched their own speaker {agreement}% of the time." : "") +
                    (skipped > 0 ? $" {skipped:N0} line(s) on tracks with no labeled lines (for example the microphone) were left as they were." : ""));
            }
            else if (changed > 0)
            {
                Notify($"Auto-filled {changed:N0} line(s) by voice" +
                    (perSpeaker.Length > 0 ? ": " + string.Join(", ", perSpeaker.Take(6).Select(item => $"{item.Item1} {item.Item2:N0}")) : "") + ".");
            }
            return summary;
        }
        finally { gate.Release(); }
    }

    private static long SampleSpan(TranscriptRow row) => Math.Max(0, (row.EndTicks - row.StartTicks) * 16000 / TimeSpan.TicksPerSecond);

    private static string? PickVoice(float[] vector, Dictionary<string, float[][]> speakers, float[]? skip)
    {
        var ranked = speakers.Select(speaker =>
            {
                var scores = speaker.Value.Where(example => !ReferenceEquals(example, skip)).Select(example => Dot(vector, example))
                    .OrderByDescending(score => score).Take(3).ToArray();
                return (Speaker: speaker.Key, Score: scores.Length == 0 ? double.NegativeInfinity : scores.Average());
            })
            .Where(item => !double.IsNegativeInfinity(item.Score)).OrderByDescending(item => item.Score).ToArray();
        if (ranked.Length == 0) return null;
        if (ranked[0].Speaker.StartsWith(VoiceCandidatePrefix, StringComparison.Ordinal))
            return ranked[0].Score >= VoiceLibrary.MatchThreshold &&
                   (ranked.Length == 1 || ranked[0].Score - ranked[1].Score >= VoiceMatchMargin)
                ? ranked[0].Speaker
                : null;
        if (ranked.Length == 1) return ranked[0].Score >= VoiceSoloThreshold ? ranked[0].Speaker : null;
        return ranked[0].Score >= VoiceMatchThreshold && ranked[0].Score - ranked[1].Score >= VoiceMatchMargin ? ranked[0].Speaker : null;
    }

    private static double Dot(float[] a, float[] b)
    {
        double sum = 0;
        for (var i = 0; i < a.Length; i++) sum += (double)a[i] * b[i];
        return sum;
    }

    // Fingerprints are cached per line in the session folder, so running the fill again after labeling more lines is quick.
    private async Task<Dictionary<string, float[]?>> EmbedRowsAsync(StoredSession session, IReadOnlyList<TranscriptRow> rows,
        IProgress<string>? progress, CancellationToken cancellationToken)
    {
        var cachePath = Path.Combine(session.Directory, "voice-fingerprints.json");
        static string Key(TranscriptRow row) => $"{row.Id}:{row.TrackId:N}:{row.EndTicks - row.StartTicks}";
        var cache = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            if (File.Exists(cachePath) && new FileInfo(cachePath).Length < 256L * 1024 * 1024)
                cache = JsonSerializer.Deserialize<Dictionary<string, string>>(await File.ReadAllTextAsync(cachePath, cancellationToken)) ?? cache;
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { }
        var result = new Dictionary<string, float[]?>(StringComparer.Ordinal);
        var missing = new List<TranscriptRow>();
        foreach (var row in rows)
        {
            if (cache.TryGetValue(Key(row), out var encoded))
            {
                var vector = encoded.Length == 0 ? null : DecodeVector(encoded);
                if (encoded.Length == 0 || vector is not null) { result[row.Id] = vector; continue; }
            }
            missing.Add(row);
        }
        if (missing.Count > 0)
        {
            await using var service = CreateDiarizer(session.Id);
            if (service is not ISpeakerEmbeddingService embedder)
                throw new InvalidOperationException("Voice matching is not available in this build.");
            var chunks = new Dictionary<Guid, IReadOnlyList<StoredAudioChunk>>();
            var work = Path.Combine(session.Directory, "work");
            Directory.CreateDirectory(work);
            var done = rows.Count - missing.Count;
            for (var next = 0; next < missing.Count;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report($"Listening to each line's voice: {done:N0} of {rows.Count:N0} lines…");
                var path = Path.Combine(work, $"voices-{Guid.NewGuid():N}.pcm16");
                var batch = new List<(TranscriptRow Row, SpeakerEmbeddingClip? Clip)>();
                long samples = 0;
                try
                {
                    await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65_536, true))
                        while (next < missing.Count && batch.Count < VoiceBatchClips && samples < VoiceBatchSamples)
                        {
                            var row = missing[next++];
                            if (!chunks.TryGetValue(row.TrackId, out var trackChunks)) chunks[row.TrackId] = trackChunks = Store.GetChunks(row.TrackId);
                            var added = await AppendRowAudioAsync(output, trackChunks, row.StartTicks, row.EndTicks, VoiceClipMaxSamples, 0, cancellationToken);
                            batch.Add((row, added >= VoiceClipMinSamples ? new SpeakerEmbeddingClip(samples, (int)added) : null));
                            samples += added;
                        }
                    var clips = batch.Where(item => item.Clip is not null).Select(item => item.Clip!).ToArray();
                    var embedded = clips.Length == 0 ? [] : await embedder.EmbedAsync(path, samples, clips, cancellationToken);
                    var index = 0;
                    foreach (var (row, clip) in batch)
                    {
                        var vector = clip is null ? null : embedded[index++];
                        result[row.Id] = vector;
                        cache[Key(row)] = vector is null ? "" : EncodeVector(vector);
                    }
                    done += batch.Count;
                }
                finally { if (File.Exists(path)) File.Delete(path); }
            }
            try
            {
                var partial = cachePath + ".partial";
                await File.WriteAllTextAsync(partial, JsonSerializer.Serialize(cache), CancellationToken.None);
                File.Move(partial, cachePath, true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        progress?.Report($"Matching {rows.Count:N0} lines to the speakers you labeled…");
        return result;
    }

    private static string EncodeVector(float[] vector)
    {
        var bytes = new byte[vector.Length * 4];
        Buffer.BlockCopy(vector, 0, bytes, 0, bytes.Length);
        return Convert.ToBase64String(bytes);
    }

    private static float[]? DecodeVector(string encoded)
    {
        try
        {
            var bytes = Convert.FromBase64String(encoded);
            if (bytes.Length != 256 * 4) return null;
            var vector = new float[256];
            Buffer.BlockCopy(bytes, 0, vector, 0, bytes.Length);
            return vector.All(float.IsFinite) ? vector : null;
        }
        catch (FormatException) { return null; }
    }

    private static bool SameName(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    private void StartBackground(Func<CancellationToken, Task> work)
    {
        var id = Guid.NewGuid();
        var task = Task.Run(async () =>
        {
            try { await work(shutdown.Token); }
            catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { }
            catch (Exception error) when (IsOperational(error)) { Notify("Learning the speaker's voice failed: " + error.Message, error); }
            finally { backgroundTasks.TryRemove(id, out _); }
        });
        backgroundTasks[id] = task;
        if (task.IsCompleted) backgroundTasks.TryRemove(id, out _);
    }

    private const int MaximumEnrollmentSamples = 60 * 16000;

    // Embeds the user-labeled lines' audio into that speaker's voice profile, then re-checks unresolved windows.
    private async Task LearnVoiceAsync(Guid sessionId, StoredSpeaker speaker, Guid speakerGuid, string[] segmentIds, CancellationToken token)
    {
        var allIds = segmentIds.Concat(Store.GetLabeledSegmentIdsForSession(sessionId, speaker.Id))
            .Distinct(StringComparer.Ordinal).ToArray();
        var rows = Store.GetSegments(sessionId, allIds)
            .Where(row => !row.Provenance.StartsWith("WebVTT ", StringComparison.Ordinal) && row.EndTicks - row.StartTicks >= TimeSpan.TicksPerSecond)
            .ToArray();
        if (rows.Length == 0) return;
        var workPath = Path.Combine(Store.GetSession(sessionId).Directory, "work", $"enroll-{Guid.NewGuid():N}.pcm16");
        Directory.CreateDirectory(Path.GetDirectoryName(workPath)!);
        try
        {
            long samples = 0;
            var used = 0;
            await using (var output = new FileStream(workPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65_536, true))
            {
                var chunks = new Dictionary<Guid, IReadOnlyList<StoredAudioChunk>>();
                foreach (var row in rows)
                {
                    const int gap = 16000 / 4;
                    if (samples + gap + 16000 > MaximumEnrollmentSamples) break;
                    if (!chunks.TryGetValue(row.TrackId, out var trackChunks)) chunks[row.TrackId] = trackChunks = Store.GetChunks(row.TrackId);
                    var separator = samples == 0 ? 0 : gap;
                    var added = await AppendRowAudioAsync(output, trackChunks, row.StartTicks, row.EndTicks,
                        MaximumEnrollmentSamples - samples - separator, separator, token);
                    if (added == 0) continue;
                    samples += separator + added;
                    used++;
                }
            }
            if (samples < 16000 * 3 / 2)
            {
                Notify($"The labeled line(s) are too short to learn {speaker.Name}'s voice. Labeling a longer line teaches it.");
                return;
            }
            string? absorbed = null, soundsLike = null;
            StoredVoice? remembered = null;
            await registryGate.WaitAsync(token);
            try
            {
                var registry = LoadRegistry(sessionId, out _);
                await using var service = CreateDiarizer(sessionId);
                if (service is not ISpeakerEnrollmentService enrollment) return;
                var result = await enrollment.EnrollAsync(new(sessionId, rows[0].TrackId, workPath, samples, rows[0].StartTicks),
                    registry, new(speakerGuid, speaker.Name), token);
                if (!result.Diagnostics.Any(item => item.StartsWith("Enrolled:", StringComparison.Ordinal)))
                {
                    Notify($"Not enough clear speech in the labeled line(s) to learn {speaker.Name}'s voice yet. Labeling a longer line teaches it.");
                    return;
                }
                Store.SetSpeakerRegistry(sessionId, CoreRegistrySerializer.Serialize(result.Registry));
                // The voice already belongs to another profile. An automatic "Speaker N" is the same person under a
                // placeholder name, so fold it in; a speaker the user named is only pointed out.
                var similarId = result.Diagnostics.Where(item => item.StartsWith("SimilarTo:", StringComparison.Ordinal))
                    .Select(item => item.Split(':')[1]).FirstOrDefault();
                var current = Store.GetSpeakers(sessionId);
                var labeled = current.FirstOrDefault(item => item.Id == speaker.Id);
                if (similarId is not null && current.FirstOrDefault(item => item.Id == similarId) is { } similar && labeled is not null)
                {
                    if (IsAutomaticName(similar.Name) && !IsAutomaticName(labeled.Name)) { MergeLocked(sessionId, similar, labeled); absorbed = similar.Name; }
                    else soundsLike = similar.Name;
                }
                else if (labeled is not null && !IsAutomaticName(labeled.Name) &&
                         VoiceLibrary.FromSession(result.Registry, speakerGuid) is { } enrolledPrint)
                {
                    var autoCandidates = current
                        .Where(item => item.Id != labeled.Id && IsAutomaticName(item.Name) && Guid.TryParse(item.Id, out _))
                        .Select(item => (Speaker: item, Print: VoiceLibrary.FromSession(result.Registry, Guid.Parse(item.Id))))
                        .Where(item => item.Print is not null).ToArray();
                    if (autoCandidates.Length > 0 &&
                        VoiceLibrary.BestMatch(enrolledPrint, autoCandidates.Select(item => item.Print!).ToArray(), out _) is { } matchIndex)
                    {
                        var matched = autoCandidates[matchIndex].Speaker;
                        MergeLocked(sessionId, matched, labeled);
                        absorbed = matched.Name;
                    }
                }
                remembered = SyncVoiceLocked(sessionId, speaker.Id, renamed: false, force: false);
                if (remembered is not null)
                {
                    var recognized = RecognizeVoicesLocked(sessionId, force: false);
                    if (recognized.Count > 0 && absorbed is null) absorbed = string.Join(", ", recognized);
                }
            }
            finally { registryGate.Release(); }
            if (absorbed is not null) TranscriptChanged?.Invoke(sessionId);
            var requeued = RequeueSpeakerWindows(sessionId, onlyUnresolved: true);
            Notify($"Learned {speaker.Name}'s voice from {used} labeled line(s)." +
                (absorbed is not null ? $" It matches {absorbed}, so {absorbed}'s lines are now {speaker.Name}." : "") +
                (soundsLike is not null ? $" It sounds like {soundsLike}; if they are the same person, rename {soundsLike} to {speaker.Name} to merge them." : "") +
                (remembered is not null ? " Remembered for future recordings." : "") +
                (requeued > 0 ? $" Re-checking {requeued} window(s) that still have unknown speakers." : ""));
        }
        finally { if (File.Exists(workPath)) File.Delete(workPath); }
    }

    private static async Task<long> AppendRowAudioAsync(Stream output, IReadOnlyList<StoredAudioChunk> chunks, long startTicks, long endTicks,
        long maximumSamples, int leadingSilence, CancellationToken token)
    {
        long written = 0;
        foreach (var chunk in chunks)
        {
            var chunkEnd = chunk.StartTicks + chunk.SampleCount * TimeSpan.TicksPerSecond / 16000L;
            if (chunkEnd <= startTicks || chunk.StartTicks >= endTicks) continue;
            var from = Math.Max(0, (startTicks - chunk.StartTicks) * 16000 / TimeSpan.TicksPerSecond);
            var to = Math.Min(chunk.SampleCount, (endTicks - chunk.StartTicks) * 16000 / TimeSpan.TicksPerSecond);
            var count = Math.Min(to - from, maximumSamples - written);
            if (count <= 0) continue;
            if (written == 0 && leadingSilence > 0) await output.WriteAsync(new byte[leadingSilence * 2], token);
            await using var input = new FileStream(chunk.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 65_536, true);
            if (input.Length != chunk.SampleCount * 2L)
                throw new InvalidDataException("A normalized chunk does not match its committed PCM16 sample count.");
            input.Position = from * 2;
            var buffer = new byte[count * 2];
            await input.ReadExactlyAsync(buffer, token);
            await output.WriteAsync(buffer, token);
            written += count;
            if (written >= maximumSamples) break;
        }
        return written;
    }

    // Queues finished speaker-analysis windows to run again with the current registry.
    private int RequeueSpeakerWindows(Guid sessionId, bool onlyUnresolved)
    {
        if (!DiarizationModelsReady) return 0;
        var jobs = Store.GetProviderJobs(sessionId, DiarizationProvider);
        var jobChunks = jobs.Select(job => job.ChunkId).ToHashSet();
        var selected = new List<Guid>();
        foreach (var group in jobs.Where(job => job.State == "Succeeded").GroupBy(job => job.TrackId))
        {
            if (!onlyUnresolved) { selected.AddRange(group.Select(job => job.Id)); continue; }
            var chunks = Store.GetChunks(group.Key);
            var index = new Dictionary<Guid, int>();
            for (var i = 0; i < chunks.Count; i++) index[chunks[i].Id] = i;
            foreach (var job in group)
            {
                if (!index.TryGetValue(job.ChunkId, out var last)) continue;
                var first = last;
                long total = chunks[last].SampleCount;
                while (first > 0 && total + chunks[first - 1].SampleCount <= Pcm16Audio.MaximumSamples &&
                       RecognitionWindowBuilder.Adjacent(chunks[first - 1], chunks[first]) && !jobChunks.Contains(chunks[first - 1].Id))
                    total += chunks[--first].SampleCount;
                var end = chunks[last].StartTicks + chunks[last].SampleCount * TimeSpan.TicksPerSecond / 16000L;
                if (Store.GetTurns(group.Key, chunks[first].StartTicks, end).Any(turn => turn.SpeakerId is null)) selected.Add(job.Id);
            }
        }
        var count = Store.RequeueJobs(selected, onlyUnresolved ? sessionId : null);
        if (count > 0) wake.Release();
        return count;
    }

    public void PauseTranscription(Guid sessionId)
    {
        Store.PauseJobs(sessionId);
        CancelActiveJobs(lane => lane.Session == sessionId);
        Notify("Transcription paused; recording and retained originals are unaffected.");
    }

    public void ResumeTranscription(Guid sessionId)
    {
        var session = Store.GetSession(sessionId);
        if (settings.CloudBlockReason is not null && session.CloudConsent && RequireProvider(session.ProviderId).IsCloud)
            UpdateSettings(current => current with { CloudBlockReason = null });
        Store.ResumeJobs(sessionId);
        if (session.State is "Recoverable" or "Importing" or "Faulted" && !mediaTasks.ContainsKey(sessionId) &&
            RecordingSessionId != sessionId)
        {
            _ = ObserveRecoveryAsync(session);
        }
        wake.Release();
        Notify("Durable work resumed. Cloud jobs still require the session's explicit upload consent.");
    }

    public void CancelTranscription(Guid sessionId)
    {
        Store.CancelJobs(sessionId);
        CancelActiveJobs(lane => lane.Session == sessionId);
        if (mediaCancellation.TryGetValue(sessionId, out var cancellation)) cancellation.Cancel();
        Notify("Transcription/import work canceled. Existing source audio, chunks, and completed results are retained.");
    }

    public void SetCloudConsent(Guid sessionId, bool consent)
    {
        Store.SetConsent(sessionId, consent);
        if (!consent) CancelActiveJobs(lane => lane.Session == sessionId && lane.Cloud);
        wake.Release();
        Notify(consent ? "This session permits NVIDIA submission of its recorded/imported audio tracks."
            : "Future NVIDIA uploads are disabled. Audio already sent cannot be recalled.");
    }

    public async Task<SessionDeletion> DeleteSessionsAsync(IReadOnlyCollection<Guid> sessionIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sessionIds);
        var ids = sessionIds.ToHashSet();
        if (ids.Count == 0) return new(0, []);
        if (RecordingSessionId is { } recording && ids.Contains(recording))
            throw new InvalidOperationException("Stop the recording before deleting its session.");
        foreach (var id in ids)
        {
            if (mediaCancellation.TryGetValue(id, out var media)) media.Cancel();
            try { Store.CancelJobs(id); }
            catch (InvalidOperationException) { }
        }
        CancelActiveJobs(lane => lane.Session is { } session && ids.Contains(session));
        // Let canceled work release its files before they are removed; voice learning is not per-session cancelable.
        var running = ids.Select(id => mediaTasks.TryGetValue(id, out var task) ? task : null)
            .Concat(AllLanes.Where(lane => lane.Session is { } s && ids.Contains(s)).Select(lane => lane.Task))
            .Concat(backgroundTasks.Values)
            .OfType<Task>().ToArray();
        if (running.Length > 0)
            await Task.WhenAny(Task.WhenAll(running), Task.Delay(TimeSpan.FromSeconds(30), cancellationToken));
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await playback.StopAsync(CancellationToken.None);
            if (timelinePlayer is not null) await timelinePlayer.StopAsync();
        }
        catch (Exception error) when (IsOperational(error)) { }

        var sessionsRoot = Path.Combine(Store.RootDirectory, "sessions") + Path.DirectorySeparatorChar;
        var deleted = 0;
        var leftovers = new List<string>();
        foreach (var id in ids)
        {
            var merged = Store.GetMergedFolders(id);
            var directory = await Task.Run(() => Store.DeleteSession(id), CancellationToken.None);
            analysisCache.Forget(id);
            if (directory is null) continue;
            deleted++;
            foreach (var folder in merged.Prepend(directory))
            {
                var full = Path.GetFullPath(folder);
                if (full.StartsWith(sessionsRoot, StringComparison.OrdinalIgnoreCase) && !await TryDeleteDirectoryAsync(full))
                    leftovers.Add(full);
            }
        }
        var what = deleted == 1 ? "1 session and its" : $"{deleted:N0} sessions and their";
        Notify(leftovers.Count == 0
            ? $"Deleted {what} retained audio."
            : $"Deleted {what} records. {leftovers.Count:N0} folder(s) were in use and remain on disk: {string.Join("; ", leftovers)}",
            leftovers.Count > 0);
        return new(deleted, leftovers);
    }

    /// <summary>
    /// Stitches sessions into the earliest one: each later session's audio tracks, transcript, speakers and jobs follow
    /// it on one timeline, in recording order. The earliest keeps its name, provider and consent; the others are removed.
    /// </summary>
    public async Task<StoredSession> MergeSessionsAsync(IReadOnlyCollection<Guid> sessionIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sessionIds);
        await captureGate.WaitAsync(cancellationToken);
        try
        {
            var sessions = sessionIds.Distinct().Select(Store.GetSession).OrderBy(session => session.CreatedUtc).ToArray();
            if (sessions.Length < 2) throw new ArgumentException("Choose at least two sessions to merge.");
            foreach (var session in sessions)
            {
                if (RecordingSessionId == session.Id)
                    throw new InvalidOperationException($"Stop recording \"{session.Name}\" before merging it.");
                if (mediaTasks.ContainsKey(session.Id) || session.State is not ("Recorded" or "Created" or "Faulted"))
                    throw new InvalidOperationException(session.State == "Recoverable"
                        ? $"\"{session.Name}\" has interrupted audio to recover. Resume it (Jobs → Resume) first, then merge."
                        : $"\"{session.Name}\" is still {session.State.ToLowerInvariant()}. Wait for it to finish, then merge.");
            }
            var target = sessions[0];
            foreach (var source in sessions.Skip(1)) await MergeIntoAsync(target.Id, source, cancellationToken);
            wake.Release();
            TranscriptChanged?.Invoke(target.Id);
            Notify($"Merged {sessions.Length:N0} sessions into \"{target.Name}\"; later recordings follow the earlier ones on one timeline.");
            return Store.GetSession(target.Id);
        }
        finally { captureGate.Release(); }
    }

    private async Task MergeIntoAsync(Guid targetId, StoredSession source, CancellationToken cancellationToken)
    {
        // No new claims for the source; merging invalidates leases, so a result still in flight is rejected and simply reruns.
        Store.SetProcessingStateOnly(source.Id, "Paused");
        try
        {
            for (var i = 0; i < 200 && AllLanes.Any(lane => lane.Session == source.Id); i++)
            {
                CancelActiveJobs(lane => lane.Session == source.Id);
                await Task.Delay(50, cancellationToken);
            }
            // Speaker analysis replaces the registry after inference; it must not interleave with the combined registry.
            await registryGate.WaitAsync(cancellationToken);
            try
            {
                var plan = await Task.Run(() => PlanMerge(Store.GetSession(targetId), Store.GetSession(source.Id)), cancellationToken);
                await Task.Run(() => Store.MergeSessions(plan), CancellationToken.None);
            }
            finally { registryGate.Release(); }
        }
        catch
        {
            try { Store.SetProcessingStateOnly(source.Id, source.ProcessingState); }
            catch (Exception error) when (IsOperational(error)) { }
            throw;
        }
    }

    /// <summary>
    /// Cuts the session's retained 16 kHz audio again into phrases with the current pause setting and transcribes it from
    /// scratch, then re-runs speaker analysis. Lines the user labeled by hand pass their speaker to the new lines by time;
    /// text edits are discarded. Streams the audio, so multi-hour sessions need little memory.
    /// </summary>
    public async Task ResplitSessionAsync(Guid sessionId, IProgress<string>? progress = null, CancellationToken cancellationToken = default, string? providerId = null)
    {
        await captureGate.WaitAsync(cancellationToken);
        try
        {
            var session = Store.GetSession(sessionId);
            if (RecordingSessionId == sessionId) throw new InvalidOperationException("Stop the recording before re-transcribing it.");
            if (mediaTasks.ContainsKey(sessionId) || session.State is not ("Recorded" or "Created" or "Faulted"))
                throw new InvalidOperationException(session.State == "Recoverable"
                    ? $"\"{session.Name}\" has interrupted audio to recover. Resume it (Jobs → Resume) first, then re-transcribe."
                    : $"\"{session.Name}\" is still {session.State.ToLowerInvariant()}. Wait for it to finish, then re-transcribe.");
            var targetProviderId = string.IsNullOrWhiteSpace(providerId) ? session.ProviderId : providerId.Trim();
            RequireProvider(targetProviderId);
            var tracks = Store.GetTracks(sessionId).Select(track => (Track: track, Chunks: Store.GetChunks(track.Id)))
                .Where(item => item.Chunks.Count > 0).ToArray();
            if (tracks.Length == 0) throw new InvalidOperationException("This session has no recorded or imported audio to re-transcribe.");
            var pause = PhrasePauseMilliseconds;
            var stamp = "resplit-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
            var directories = new List<string>();
            var replaced = false;
            // No new claims for this session; a result still in flight is rejected once its job is gone.
            Store.SetProcessingStateOnly(sessionId, "Paused");
            try
            {
                for (var i = 0; i < 200 && AllLanes.Any(lane => lane.Session == sessionId); i++)
                {
                    CancelActiveJobs(lane => lane.Session == sessionId);
                    await Task.Delay(50, cancellationToken);
                }
                var planned = new Dictionary<Guid, IReadOnlyList<StoredAudioChunk>>();
                foreach (var (track, chunks) in tracks)
                {
                    var directory = Path.Combine(session.Directory, "normalized", track.Id.ToString("N"), stamp);
                    directories.Add(directory);
                    planned[track.Id] = await Task.Run(() => ResplitTrack(session.Id, track, chunks, directory, pause, progress, cancellationToken),
                        cancellationToken);
                }
                await Task.Run(() => Store.ReplaceTrackChunks(planned), CancellationToken.None);
                replaced = true;
                if (!string.Equals(targetProviderId, session.ProviderId, StringComparison.Ordinal))
                {
                    Store.SetProvider(sessionId, targetProviderId, session.Language);
                    session = session with { ProviderId = targetProviderId };
                }
                Store.SetProcessingStateOnly(sessionId, "Running");
                foreach (var chunk in planned.Values.SelectMany(list => list).OrderBy(chunk => chunk.StartTicks)) QueueAsr(chunk, session);
                if (DiarizationModelsReady) QueueDiarization(sessionId);
                wake.Release();
                TranscriptChanged?.Invoke(sessionId);
                foreach (var (_, chunks) in tracks)
                    foreach (var chunk in chunks)
                        try { File.Delete(chunk.Path); }
                        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                var before = tracks.Sum(item => item.Chunks.Count);
                var after = planned.Values.Sum(list => list.Count);
                Notify($"Re-cut \"{session.Name}\" with a {pause:N0} ms pause: {before:N0} chunks became {after:N0} phrases. " +
                       "They are being transcribed again" + (DiarizationModelsReady ? " and speakers re-analyzed" : "") +
                       "; lines you labeled keep their speaker, and speakers fill in automatically.");
            }
            finally
            {
                if (!replaced)
                {
                    try { Store.SetProcessingStateOnly(sessionId, session.ProcessingState); }
                    catch (Exception error) when (IsOperational(error)) { }
                    foreach (var directory in directories)
                        try { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
                        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                }
            }
        }
        finally { captureGate.Release(); }
    }

    private static List<StoredAudioChunk> ResplitTrack(Guid sessionId, StoredTrack track, IReadOnlyList<StoredAudioChunk> chunks,
        string directory, int pauseMilliseconds, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(directory);
        var result = new List<StoredAudioChunk>();
        var runs = new List<List<StoredAudioChunk>>();
        foreach (var chunk in chunks)
        {
            if (runs.Count > 0 && RecognitionWindowBuilder.Adjacent(runs[^1][^1], chunk)) runs[^1].Add(chunk);
            else runs.Add([chunk]);
        }
        var totalSamples = chunks.Sum(chunk => (long)chunk.SampleCount);
        long done = 0;
        var lastPercent = -1;
        void Report(long samples)
        {
            var percent = totalSamples == 0 ? 100 : (int)(samples * 50 / totalSamples);
            if (percent / 5 == lastPercent / 5) return;
            lastPercent = percent;
            progress?.Report($"Re-cutting {track.Name} into phrases… {percent}%");
        }
        var frame = new byte[PhraseSplitter.FrameSamples * 2];
        foreach (var run in runs)
        {
            var runSamples = run.Sum(chunk => (long)chunk.SampleCount);
            var loudness = new List<float>((int)(runSamples / PhraseSplitter.FrameSamples + 1));
            using (var reader = new ChunkRunReader(run))
            {
                int read;
                while ((read = reader.Read(frame)) > 0)
                {
                    loudness.Add(PhraseSplitter.FrameRms(System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(frame.AsSpan(0, read & ~1))));
                    if (loudness.Count % 6000 == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        Report(2 * done + reader.Position / 2);
                    }
                }
            }
            var ends = PhraseSplitter.Plan(loudness, runSamples, pauseMilliseconds, LivePauseSplitAfterMilliseconds, ResplitMaxChunkMilliseconds);
            var offsets = new long[run.Count];
            for (var i = 1; i < run.Count; i++) offsets[i] = offsets[i - 1] + run[i - 1].SampleCount;
            using (var reader = new ChunkRunReader(run))
            {
                long position = 0;
                var buffer = new byte[65_536];
                foreach (var end in ends)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var count = checked((int)(end - position));
                    var index = Array.FindLastIndex(offsets, offset => offset <= position);
                    var owner = run[index];
                    var within = position - offsets[index];
                    var source = JsonSerializer.Deserialize<NormalizedChunk>(owner.MetadataJson)
                        ?? throw new InvalidDataException("Normalized source timing metadata is missing.");
                    var id = Guid.NewGuid();
                    var path = Path.Combine(directory, id.ToString("N") + ".pcm16");
                    using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65_536))
                    {
                        var remaining = count * 2L;
                        while (remaining > 0)
                        {
                            var read = reader.Read(buffer.AsSpan(0, (int)Math.Min(buffer.Length, remaining)));
                            if (read == 0) throw new EndOfStreamException("A normalized chunk ended before its committed sample count.");
                            output.Write(buffer, 0, read);
                            remaining -= read;
                        }
                        output.Flush(true);
                    }
                    var startTicks = checked(owner.StartTicks + within * TimeSpan.TicksPerSecond / 16000L);
                    var rate = source.SourceFormat.SampleRate;
                    var normalized = new NormalizedChunk(id, track.Id, path, checked(owner.StartSample + within), count,
                        checked(source.SourceFrameOffset + Core.AudioTime.Scale(within, rate, 16000)), Core.AudioTime.Scale(count, rate, 16000),
                        source.SourceFormat, startTicks, source.ContinuityId, source.NativeChunkId);
                    result.Add(new(id, sessionId, track.Id, path, normalized.NormalizedStartSample, count, startTicks,
                        JsonSerializer.Serialize(normalized)));
                    position = end;
                    Report(2 * done + runSamples + position);
                }
            }
            done += runSamples;
        }
        return result;
    }

    // Reads consecutive normalized chunk files as one PCM16 stream.
    private sealed class ChunkRunReader(IReadOnlyList<StoredAudioChunk> chunks) : IDisposable
    {
        private int index = -1;
        private FileStream? current;
        public long Position { get; private set; }

        public int Read(Span<byte> destination)
        {
            var total = 0;
            while (total < destination.Length)
            {
                if (current is null)
                {
                    if (++index >= chunks.Count) break;
                    current = new FileStream(chunks[index].Path, FileMode.Open, FileAccess.Read, FileShare.Read, 65_536);
                    if (current.Length != chunks[index].SampleCount * 2L)
                        throw new InvalidDataException("A normalized chunk does not match its committed PCM16 sample count.");
                }
                var read = current.Read(destination[total..]);
                if (read == 0) { current.Dispose(); current = null; continue; }
                total += read;
            }
            Position += total;
            return total;
        }

        public void Dispose() => current?.Dispose();
    }

    private SessionMerge PlanMerge(StoredSession target, StoredSession source)
    {
        var offset = AppendStartTicks(target);
        var part = AudioParts(Store.GetTracks(target.Id));
        var tracks = new List<(Guid, string, string?)>();
        var archive = new List<(Guid, string)>();
        var normalized = new List<(Guid, string)>();
        foreach (var track in Store.GetTracks(source.Id))
        {
            if (track.Kind is "Loopback" or "Imported") part++;
            var name = track.Kind == "Transcript" || part <= 1 ? track.Name
                : System.Text.RegularExpressions.Regex.Replace(track.Name, @" \(part \d+\)$", "") + $" (part {part})";
            var metadata = track.MetadataJson;
            if (track.Kind == "Imported" && metadata is not null)
            {
                var checkpoint = ReadImport(track);
                metadata = JsonSerializer.Serialize(checkpoint with { SessionOffsetTicks = checked(checkpoint.SessionOffsetTicks + offset) });
            }
            tracks.Add((track.Id, name, metadata));
            foreach (var manifest in Store.GetArchiveManifests(track.Id))
            {
                var chunk = DeserializeNative(manifest);
                archive.Add((chunk.Id, JsonSerializer.Serialize(chunk with { SessionStartTicks = checked(chunk.SessionStartTicks + offset) })));
            }
            foreach (var chunk in Store.GetChunks(track.Id))
            {
                var decoded = JsonSerializer.Deserialize<NormalizedChunk>(chunk.MetadataJson)
                    ?? throw new InvalidDataException("Normalized source timing metadata is missing.");
                normalized.Add((chunk.Id, JsonSerializer.Serialize(decoded with { SessionStartTicks = checked(decoded.SessionStartTicks + offset) })));
            }
        }
        var (names, merges, registry) = PlanSpeakerMerge(target, source, offset);
        return new(target.Id, source.Id, offset, tracks, archive, normalized, names, merges, registry);
    }

    /// <summary>
    /// Automatic labels of the later session are renumbered after the earlier session's speakers; a name you gave
    /// that the earlier session also has is the same person, so the two are combined. Voice profiles are carried over.
    /// </summary>
    private (Dictionary<string, string> Names, Dictionary<string, string> Merges, string? Registry) PlanSpeakerMerge(
        StoredSession target, StoredSession source, long offset)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var merges = new Dictionary<string, string>(StringComparer.Ordinal);
        SpeakerRegistrySnapshot? targetRegistry = null, sourceRegistry = null;
        try
        {
            var targetJson = Store.GetSpeakerRegistry(target.Id);
            var sourceJson = Store.GetSpeakerRegistry(source.Id);
            targetRegistry = targetJson is null ? new(target.Id, 0, []) : CoreRegistrySerializer.Deserialize(targetJson);
            sourceRegistry = sourceJson is null ? null : CoreRegistrySerializer.Deserialize(sourceJson);
        }
        catch (Exception error) when (error is InvalidDataException or JsonException)
        {
            Notify("Voice profiles could not be combined (" + error.Message + "); speaker labels are kept.", true);
            targetRegistry = null;
            sourceRegistry = null;
        }
        var entries = sourceRegistry?.Speakers ?? [];
        var next = targetRegistry?.Speakers.Select(entry => entry.Identity.Number).DefaultIfEmpty(0).Max() ?? 0;
        var numbers = entries.OrderBy(entry => entry.Identity.Number).ToDictionary(entry => entry.Identity.Id, _ => ++next);
        var targetSpeakers = Store.GetSpeakers(target.Id);
        var targetIds = targetSpeakers.Select(speaker => speaker.Id).ToHashSet(StringComparer.Ordinal);
        var byName = targetSpeakers.GroupBy(speaker => speaker.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Id, StringComparer.OrdinalIgnoreCase);
        foreach (var speaker in Store.GetSpeakers(source.Id))
        {
            if (targetIds.Contains(speaker.Id)) continue;
            var entry = entries.FirstOrDefault(item => item.Identity.Id.ToString("D") == speaker.Id);
            if (entry is not null && speaker.Name.Trim() == $"Speaker {entry.Identity.Number}")
                names[speaker.Id] = $"Speaker {numbers[entry.Identity.Id]}";
            else if (byName.TryGetValue(speaker.Name.Trim(), out var into)) merges[speaker.Id] = into;
        }
        if (targetRegistry is null || sourceRegistry is null || entries.Length == 0) return (names, merges, null);

        var ids = entries.ToDictionary(entry => entry.Identity.Id, entry => entry.Identity.Id);
        var voiced = targetRegistry.Speakers.Select(entry => entry.Identity.Id).ToHashSet();
        var tombstones = new Dictionary<Guid, Guid>();
        foreach (var (from, into) in merges)
        {
            if (!Guid.TryParse(from, out var fromId) || !ids.ContainsKey(fromId) || !Guid.TryParse(into, out var intoId)) continue;
            // Keep both voices under the earlier speaker; if that speaker has no voice yet, this one becomes theirs.
            if (voiced.Contains(intoId)) tombstones[fromId] = intoId;
            else ids[fromId] = intoId;
        }
        var moved = entries.Select(entry =>
        {
            var id = ids[entry.Identity.Id];
            Guid? mergedInto = tombstones.TryGetValue(entry.Identity.Id, out var tombstone) ? tombstone
                : entry.Identity.MergedIntoId is { } old ? (Guid?)ids.GetValueOrDefault(old, old) : null;
            return entry with
            {
                Identity = entry.Identity with
                {
                    Id = id, SessionId = target.Id, Number = numbers[entry.Identity.Id], MergedIntoId = mergedInto,
                    DisplayName = names.GetValueOrDefault(entry.Identity.Id.ToString("D"), entry.Identity.DisplayName)
                },
                Representatives = entry.Representatives.Select(item => item with
                {
                    SessionId = target.Id, SpeakerId = id,
                    EvidenceStartTicks = checked(item.EvidenceStartTicks + offset), EvidenceEndTicks = checked(item.EvidenceEndTicks + offset)
                }).ToImmutableArray()
            };
        });
        var combined = new SpeakerRegistrySnapshot(target.Id, Math.Max(targetRegistry.Revision, sourceRegistry.Revision) + 1,
            targetRegistry.Speakers.Concat(moved).OrderBy(entry => entry.Identity.Number).ToImmutableArray());
        try { return (names, merges, CoreRegistrySerializer.Serialize(combined)); }
        catch (InvalidDataException error)
        {
            Notify("Voice profiles could not be combined (" + error.Message + "); speaker labels are kept.", true);
            return (names, merges, null);
        }
    }

    private static async Task<bool> TryDeleteDirectoryAsync(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (!Directory.Exists(path)) return true;
                await Task.Run(() =>
                {
                    // Retained import copies are sealed read-only.
                    foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    {
                        var attributes = File.GetAttributes(file);
                        if (attributes.HasFlag(FileAttributes.ReadOnly)) File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
                    }
                    Directory.Delete(path, true);
                });
                return true;
            }
            catch (DirectoryNotFoundException) { return true; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (attempt >= 5) return false;
                await Task.Delay(300 * attempt);
            }
        }
    }

    public Task PlayVoicePreviewAsync(Guid sessionId, string speakerId, CancellationToken cancellationToken = default)
    {
        var passage = Store.VoicePreview(sessionId, speakerId)
            ?? throw new InvalidOperationException("No labeled audio is available for this source. The voice library stores no audio.");
        return PlayCoreAsync(sessionId, passage.TrackId, passage.StartTicks,
            Math.Min(passage.EndTicks - passage.StartTicks, 8 * TimeSpan.TicksPerSecond), cancellationToken);
    }

    public Task PlayAsync(Guid sessionId, Guid trackId, long sessionTicks, CancellationToken cancellationToken = default) =>
        PlayCoreAsync(sessionId, trackId, sessionTicks, null, cancellationToken);

    private async Task PlayCoreAsync(Guid sessionId, Guid trackId, long sessionTicks, long? previewTicks, CancellationToken cancellationToken)
    {
        var track = Store.GetTracks(sessionId).Single(item => item.Id == trackId);
        if (track.Kind == "Transcript")
            throw new InvalidOperationException("This transcript has no linked recording to play.");
        if (timelinePlayer is not null)
        {
            if (previewTicks.HasValue) await timelinePlayer.StopAsync();
            else await playback.StopAsync(cancellationToken);
        }
        if (track.Kind == "Imported")
        {
            var checkpoint = ReadImport(track);
            var imported = checkpoint.Imported ?? throw new InvalidOperationException("The original media copy is not complete.");
            var format = imported.Probe.AudioStreams.Single(stream => stream.Index == imported.AudioStreamIndex).Format;
            var maximum = previewTicks ?? Math.Max(TimeSpan.TicksPerSecond, Store.GetSession(sessionId).DurationTicks - sessionTicks);
            if (timelinePlayer is not null && previewTicks is null)
            {
                await timelinePlayer.PlayAsync(new SceneQuill.Audio.PlaybackRequest(sessionTicks,
                    [new(trackId, Clips: [new(imported.ManagedOriginalPath, imported.AudioStreamIndex, checkpoint.SessionOffsetTicks,
                        format?.SampleRate ?? 16000, 0, null)])]), cancellationToken);
                return;
            }
            await playback.PlayAsync(new(new(trackId, imported.ManagedOriginalPath, format, checkpoint.SessionOffsetTicks,
                AudioStreamIndex: imported.AudioStreamIndex), sessionTicks, maximum), cancellationToken);
            return;
        }
        var chunks = Store.GetArchiveManifests(trackId).Select(DeserializeNative).OrderBy(chunk => chunk.SessionStartTicks).ToArray();
        var selected = chunks.FirstOrDefault(chunk => chunk.SessionStartTicks <= sessionTicks && chunk.SessionEndTicks > sessionTicks)
            ?? throw new InvalidOperationException("No original audio is retained at this timestamp; it may lie in a recorded gap.");
        if (timelinePlayer is not null && previewTicks is null)
        {
            await timelinePlayer.PlayAsync(new SceneQuill.Audio.PlaybackRequest(sessionTicks,
                [new(trackId, Clips: chunks.Select(chunk => new PlaybackClip(chunk.Path, 0,
                    chunk.SessionStartTicks, chunk.Format.SampleRate, 0, chunk.SourceFrameCount)).ToArray())]), cancellationToken);
            return;
        }
        await playback.PlayAsync(new(new(trackId, selected.Path, selected.Format, selected.SessionStartTicks,
            selected.SourceFrameOffset, selected.SourceFrameCount), sessionTicks,
            Math.Min(previewTicks ?? long.MaxValue, selected.SessionEndTicks - sessionTicks)), cancellationToken);
    }

    public void StopPlayback() => Task.Run(async () =>
    {
        await playback.StopAsync();
        if (timelinePlayer is not null) await timelinePlayer.StopAsync();
    }).GetAwaiter().GetResult();

    private void StartCaptureFeed(StoredSession session, Guid trackId)
    {
        // This channel coalesces notifications only. The SQLite/archive manifest is the queue of audio.
        var feed = new CaptureFeed();
        captureFeeds[trackId] = feed;
        feed.Task = Task.Run(async () =>
        {
            try
            {
                await ConsumeNormalizedAsync(session, media.NormalizeAsync(ObserveOriginals(trackId, feed, shutdown.Token),
                    LiveNormalization(session, trackId), shutdown.Token), shutdown.Token);
            }
            catch (Exception error) when (IsOperational(error))
            {
                captureFaulted = true;
                Notify("Normalization paused; originals remain recorded. " + error.Message, error);
            }
        });
    }

    private async IAsyncEnumerable<Core.NativeChunk> ObserveOriginals(Guid trackId, CaptureFeed feed,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        long nextFrame = 0;
        while (true)
        {
            foreach (var chunk in Store.GetArchiveManifests(trackId).Select(DeserializeNative).OrderBy(chunk => chunk.SourceFrameOffset))
            {
                if (chunk.SourceFrameOffset < nextFrame) continue;
                yield return chunk;
                nextFrame = chunk.SourceEndFrame;
            }
            if (!await feed.Signals.Reader.WaitToReadAsync(cancellationToken)) break;
            while (feed.Signals.Reader.TryRead(out _)) { }
        }
        foreach (var chunk in Store.GetArchiveManifests(trackId).Select(DeserializeNative).OrderBy(chunk => chunk.SourceFrameOffset))
            if (chunk.SourceFrameOffset >= nextFrame) { yield return chunk; nextFrame = chunk.SourceEndFrame; }
    }

    private void OnNativeChunk(Core.NativeChunk chunk)
    {
        try
        {
            Store.AddArchiveChunk(chunk.Id, chunk.TrackId, chunk.Path, chunk.SourceFrameOffset,
                chunk.SourceFrameCount, chunk.SessionStartTicks, JsonSerializer.Serialize(chunk));
            if (captureFeeds.TryGetValue(chunk.TrackId, out var feed)) feed.Signals.Writer.TryWrite(1);
        }
        catch (Exception error) when (IsOperational(error))
        {
            captureFaulted = true;
            Notify("Original audio was sealed, but database indexing failed; recovery is required. " + error.Message, error);
        }
    }

    private void OnLevels(Core.AudioLevels levels)
    {
        if (levels.TrackId == microphoneTrackId) microphoneLevel = levels.Peak;
        else outputLevel = levels.Peak;
        LevelsChanged?.Invoke(new(outputLevel, microphoneLevel));
    }

    private void OnCaptureFault(Core.CaptureFault fault)
    {
        captureFaulted = true;
        Notify($"Recording fault [{fault.Code}]: {fault.Message}. Review retained original chunks and gap diagnostics.", true);
        _ = StopAfterCaptureFaultAsync();
    }

    private void UpdateCaptureCheckpoint(Action update)
    {
        try { update(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            captureFaulted = true;
            Notify("Capture checkpoint failed; stopping audio must not depend on database writes. " + error.Message, true);
        }
    }

    private async Task StopAfterCaptureFaultAsync()
    {
        try { await StopRecordingAsync(CancellationToken.None); }
        catch (Exception error) when (IsOperational(error))
        {
            Notify("Capture fault cleanup needs attention; original files were retained: " + error.Message, true);
        }
    }

    private async Task RunMediaAsync(StoredSession session, Func<CancellationToken, Task> operation, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, shutdown.Token);
        if (!mediaCancellation.TryAdd(session.Id, linked))
            throw new InvalidOperationException("This session already has an import/recovery operation running.");
        try
        {
            Store.SetSessionState(session.Id, "Importing");
            var task = Task.Run(() => operation(linked.Token), CancellationToken.None);
            mediaTasks[session.Id] = task;
            await task;
            Store.SetSessionState(session.Id, "Recorded");
            Notify("Original media retained and final normalization output sealed. Queued recognition continues independently.");
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
            SetMediaRecoveryState(session.Id, "Media processing canceled. Resume replays the retained source and reuses verified completed chunks.");
            Notify("Media processing canceled; retained originals and completed chunks remain available.");
            throw;
        }
        catch (Exception error) when (IsOperational(error))
        {
            SetMediaRecoveryState(session.Id, error.Message);
            Notify("Media processing needs attention: " + error.Message, error);
            throw;
        }
        finally
        {
            mediaTasks.TryRemove(session.Id, out _);
            mediaCancellation.TryRemove(session.Id, out _);
        }
    }

    private void SetMediaRecoveryState(Guid sessionId, string error)
    {
        try { Store.SetSessionState(sessionId, "Recoverable", error); }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            Notify("Media recovery could not update its database checkpoint: " + failure.Message, true);
        }
    }

    private async Task ObserveRecoveryAsync(StoredSession session)
    {
        try { await RunMediaAsync(session, token => RecoverAndNormalizeAsync(session, token), CancellationToken.None); }
        catch (Exception error) when (IsOperational(error) || error is OperationCanceledException)
        {
            Notify("Recovery did not finish; its saved checkpoint remains resumable: " + error.Message, error);
        }
    }

    private async Task NormalizeImportedTrackAsync(StoredSession session, StoredTrack track, CancellationToken cancellationToken)
    {
        var checkpoint = ReadImport(track);
        var imported = checkpoint.Imported ?? await RecoverImportedCopyAsync(session, track, cancellationToken);
        if (imported is null)
        {
            imported = await media.CopyImportAsync(new(session.Id, track.Id, checkpoint.SourcePath, checkpoint.StreamIndex,
                Path.Combine(session.Directory, "imports")), new Progress<OperationProgress>(progress =>
                Notify($"{progress.Stage}: {progress.Completed:N0}" + (progress.Total is { } total ? $" / {total:N0}" : ""))), cancellationToken);
            Store.UpdateTrackSource(track.Id, imported.ManagedOriginalPath, imported.AudioStreamIndex,
                JsonSerializer.Serialize(checkpoint with { Imported = imported }));
        }
        else if (checkpoint.Imported is null)
            Store.UpdateTrackSource(track.Id, imported.ManagedOriginalPath, imported.AudioStreamIndex,
                JsonSerializer.Serialize(checkpoint with { Imported = imported }));
        await ConsumeNormalizedAsync(session, media.NormalizeImportAsync(imported,
            new(Path.Combine(session.Directory, "normalized", track.Id.ToString("N"))), cancellationToken), cancellationToken);
    }

    private async Task<ImportedMedia?> RecoverImportedCopyAsync(StoredSession session, StoredTrack track,
        CancellationToken cancellationToken)
    {
        var directory = Path.Combine(session.Directory, "imports");
        if (!Directory.Exists(directory)) return null;
        await Task.Run(() => MediaImporter.Recover(directory), cancellationToken);
        var candidates = new List<ManagedImport>();
        foreach (var manifest in Directory.EnumerateFiles(directory, "*.import.json"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (new FileInfo(manifest).Length > 1024 * 1024)
                throw new InvalidDataException("An import recovery manifest exceeds its size limit.");
            var candidate = JsonSerializer.Deserialize<ManagedImport>(await File.ReadAllTextAsync(manifest, cancellationToken))
                ?? throw new InvalidDataException("An import recovery manifest is invalid.");
            if (candidate.SessionId != session.Id || candidate.TrackId != track.Id) continue;
            if (!Path.GetFullPath(candidate.ManagedPath + ".import.json").Equals(Path.GetFullPath(manifest), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("An import manifest does not identify its retained file.");
            if (candidate.Stream.Index != track.AudioStreamIndex)
                throw new InvalidDataException("The retained import has a different selected audio stream.");
            await using var file = File.OpenRead(candidate.ManagedPath);
            if (file.Length != candidate.ByteLength ||
                !Convert.ToHexString(await SHA256.HashDataAsync(file, cancellationToken)).Equals(candidate.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("A retained import failed length or hash verification.");
            candidates.Add(candidate);
        }
        if (candidates.Count == 0) return null;
        if (candidates.Select(item => item.Sha256).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 1)
            throw new InvalidDataException("Conflicting retained originals need explicit recovery; no source was recopied.");
        var retained = candidates.OrderBy(item => item.ImportedAt).First();
        var probe = await media.ProbeAsync(retained.ManagedPath, cancellationToken);
        Notify("Recovered the verified managed original without recopying the external source.");
        return new(track.Id, retained.ManagedPath, retained.SourceName, retained.Sha256, retained.Stream.Index, probe, retained.ImportedAt);
    }

    private async Task RecoverAndNormalizeAsync(StoredSession session, CancellationToken cancellationToken)
    {
        var recovered = await Task.Run(() => AudioArchiveCatalog.RecoverOriginals(Path.Combine(session.Directory, "originals")), cancellationToken);
        foreach (var diagnostic in recovered.Diagnostics) Notify(diagnostic, true);
        foreach (var chunk in recovered.Chunks)
            OnNativeChunk(chunk.ToCore());
        foreach (var track in Store.GetTracks(session.Id))
        {
            if (IsMergedTrack(session, track)) continue;
            if (track.Kind == "Imported")
                await NormalizeImportedTrackAsync(session, track, cancellationToken);
            else if (track.Kind is "Loopback" or "Microphone")
                await ConsumeNormalizedAsync(session, media.NormalizeAsync(RetainedOriginals(track.Id, cancellationToken),
                    LiveNormalization(session, track.Id), cancellationToken), cancellationToken);
        }
        if (recovered.Diagnostics.Count > 0)
            throw new InvalidDataException("Original recovery reported gaps or untrusted files; see the retained archive diagnostics.");
    }

    // Merged-in tracks came from a finished session and keep their files in its folder; they never need recovery here.
    private bool IsMergedTrack(StoredSession session, StoredTrack track)
    {
        var path = track.OriginalPath ?? Store.GetChunks(track.Id).FirstOrDefault()?.Path
            ?? Store.GetArchiveManifests(track.Id).Select(DeserializeNative).FirstOrDefault()?.Path;
        return path is not null && !Path.GetFullPath(path).StartsWith(
            Path.GetFullPath(session.Directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    // Recorded tracks cut shards at capture-chunk boundaries (committed runs replay with their original layout).
    private static Core.NormalizationOptions LiveNormalization(StoredSession session, Guid trackId) =>
        new(Path.Combine(session.Directory, "normalized", trackId.ToString("N")), SealAtSourceChunks: true);

    private async IAsyncEnumerable<Core.NativeChunk> RetainedOriginals(Guid trackId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var chunk in Store.GetArchiveManifests(trackId).Select(DeserializeNative).OrderBy(chunk => chunk.SourceFrameOffset))
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return chunk;
        }
        await Task.CompletedTask;
    }

    private async Task ConsumeNormalizedAsync(StoredSession session, IAsyncEnumerable<NormalizedChunk> chunks, CancellationToken cancellationToken)
    {
        // Only word-timed providers read neighbor audio as context; others can transcribe each chunk as soon as it is sealed.
        var waitForNext = UsesNeighborContext(session.ProviderId);
        StoredAudioChunk? previous = null;
        long undiarized = 0;
        await foreach (var decoded in chunks.WithCancellation(cancellationToken))
        {
            var anchor = Store.GetArchiveManifests(decoded.TrackId).Select(DeserializeNative)
                .LastOrDefault(item => item.SourceFrameOffset <= decoded.SourceFrameOffset && item.SourceEndFrame > decoded.SourceFrameOffset);
            var chunk = anchor is null ? decoded : RecordedClockMapping.AtNativeAnchor(decoded, anchor);
            var stored = new StoredAudioChunk(chunk.Id, session.Id, chunk.TrackId, chunk.Path,
                chunk.NormalizedStartSample, checked((int)chunk.SampleCount), chunk.SessionStartTicks, JsonSerializer.Serialize(chunk));
            Store.AddNormalizedChunk(stored);
            undiarized = QueueDiarizationWindow(previous, stored, undiarized, session.Language);
            if (!waitForNext) QueueAsr(stored, session);
            else if (previous is not null) QueueAsr(previous, session);
            previous = stored;
            wake.Release();
            Notify($"Audio ready through {TimeSpan.FromTicks(chunk.SessionEndTicks):g}; recording/import is independent of recognition.");
        }
        if (previous is not null)
        {
            QueueAsr(previous, session);
            if (undiarized > 0) Store.QueueTranscription(previous, DiarizationProvider, session.Language, false);
        }
        wake.Release();
    }

    // Speaker analysis runs on ~20-second windows of consecutive chunks (queued on the window's last chunk):
    // short live chunks would otherwise each pay a full worker start and a padded 30-second inference.
    private const long DiarizationWindowSamples = 20 * 16000;

    private long QueueDiarizationWindow(StoredAudioChunk? previous, StoredAudioChunk current, long undiarized, string language)
    {
        if (previous is not null && undiarized > 0 && !RecognitionWindowBuilder.Adjacent(previous, current))
        {
            Store.QueueTranscription(previous, DiarizationProvider, language, false);
            undiarized = 0;
        }
        undiarized += current.SampleCount;
        if (undiarized < DiarizationWindowSamples) return undiarized;
        Store.QueueTranscription(current, DiarizationProvider, language, false);
        return 0;
    }

    private static bool UsesNeighborContext(string providerId) =>
        NvidiaModelCatalog.All.Any(model => model.Id == providerId && model.VerifiedWordTiming);

    private void QueueAsr(StoredAudioChunk chunk, StoredSession session) =>
        Store.QueueTranscription(chunk, session.ProviderId, session.Language, RequireProvider(session.ProviderId).IsCloud);

    private void QueueDiarization(Guid sessionId)
    {
        var session = Store.GetSession(sessionId);
        foreach (var track in Store.GetTracks(sessionId))
        {
            StoredAudioChunk? previous = null;
            long undiarized = 0;
            foreach (var chunk in Store.GetChunks(track.Id))
            {
                undiarized = QueueDiarizationWindow(previous, chunk, undiarized, session.Language);
                previous = chunk;
            }
            if (previous is not null && undiarized > 0) Store.QueueTranscription(previous, DiarizationProvider, session.Language, false);
        }
    }

    private void CancelActiveJobs(Func<JobLane, bool> predicate)
    {
        lock (jobGate)
        {
            foreach (var lane in AllLanes)
                if (lane.Cancellation is { } cancellation && predicate(lane)) _ = cancellation.CancelAsync();
        }
    }

    private async Task SchedulerAsync(JobLane[] lanes, string? provider, string? excludeProvider)
    {
        var signal = provider == DiarizationProvider ? wake.Speaker : wake.Speech;
        while (!shutdown.IsCancellationRequested && !stopping)
        {
            var batch = Task.CompletedTask;
            var count = 0;
            try
            {
                var limit = 1;
                for (; count < limit && !stopping; count++)
                {
                    if (count > 0 && IsRecording) break;
                    var job = Store.ClaimNextJob(provider, excludeProvider, RecordingSessionId);
                    if (job is null) break;
                    // Inference overlaps, but each commit waits for every earlier claim, including failed jobs.
                    var current = RunClaimAsync(lanes[count], job, batch);
                    batch = Task.WhenAll(batch, current);
                    if (count == 0 && provider == DiarizationProvider && diarizationOverride is null)
                    {
                        var speech = speechLane.Job;
                        limit = await speakerBudget.LimitAsync(IsRecording, speech is not null,
                            GpuParakeetActive && (speech is null || speech.ProviderId == SherpaParakeetProvider.ProviderId), shutdown.Token);
                    }
                }
            }
            catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { break; }
            catch (Exception error) when (error is Microsoft.Data.Sqlite.SqliteException or IOException or UnauthorizedAccessException)
            {
                Notify("The durable job queue is unavailable; capture retains its own originals. " + error.Message, true);
                try { await Task.Delay(TimeSpan.FromSeconds(5), shutdown.Token); }
                catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { break; }
                continue;
            }
            finally { await batch; }
            for (var i = count; i < lanes.Length; i++)
            {
                if (i == 0 && RecordingSessionId is { } live && lanes[i].WorkerSession == live) continue;
                try { await lanes[i].ReleaseWorkerAsync(); }
                catch (Exception error) when (IsOperational(error))
                {
                    Notify("Idle speaker worker cleanup failed; the next analysis will use a new worker.", error);
                }
            }
            if (count == 0)
            {
                try { await signal.WaitAsync(TimeSpan.FromSeconds(2), shutdown.Token); }
                catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { break; }
            }
        }
    }

    private async Task RunClaimAsync(JobLane lane, StoredJob job, Task prior)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
        lock (jobGate)
        {
            // Capture can start while SQLite claims a job. Do not start a stale claim.
            if (!stopping && (recordingSessionId is null || (recordingSessionId == job.SessionId &&
                (lane == speechLane || lane == speakerLanes[0]))))
            {
                lane.Job = job;
                lane.Interruptible = job.ProviderId is "local-whisper" or DiarizationProvider;
                lane.Cancellation = cancellation;
            }
        }
        try
        {
            if (lane.Job is null)
            {
                Store.DeferJob(job, "Waiting for live recording or shutdown.", TimeSpan.Zero);
                return;
            }
            lane.Task = ProcessJobAsync(job, lane, prior, cancellation.Token);
            await lane.Task;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Notify("The active job was interrupted; its durable source remains available.");
        }
        catch (Exception error) when (IsOperational(error))
        {
            Notify("Job bookkeeping failed; the scheduler will continue from durable checkpoints: " + error.Message, error);
            try { Store.FailJob(job, error.Message, "RetryWaiting", TimeSpan.FromSeconds(5)); }
            catch (Exception checkpointError) when (IsOperational(checkpointError))
            {
                Notify("The job checkpoint is temporarily unavailable; lease recovery remains pending: " + checkpointError.Message, true);
            }
        }
        finally
        {
            lock (jobGate)
            {
                lane.Task = null;
                lane.Cancellation = null;
                lane.Job = null;
                lane.HostedFallback = false;
                lane.Interruptible = false;
            }
        }
    }

    private async Task ProcessJobAsync(StoredJob job, JobLane lane, Task prior, CancellationToken cancellationToken)
    {
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cancellationToken = operation.Token;
        using var leaseLifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var leaseLost = 0;
        var lease = RenewLeaseAsync(job, () => { Interlocked.Exchange(ref leaseLost, 1); operation.Cancel(); }, leaseLifetime.Token);
        string? workPath = null;
        try
        {
            if (job.Cloud && settings.CloudBlockReason is { } reason)
            {
                Store.FailJob(job, reason, "Blocked");
                return;
            }
            var chunk = Store.GetChunk(job.ChunkId);
            if (job.ProviderId == DiarizationProvider)
            {
                if (!DiarizationModelsReady)
                {
                    if (ModelSetupRunning)
                    {
                        Store.DeferJob(job, "Waiting for the speaker-labeling models to download.", TimeSpan.FromSeconds(30));
                        if (DiarizationModelsReady) Store.ReleaseProviderJobs(DiarizationProvider);
                        return;
                    }
                    Store.FailJob(job, "Install the local speaker-labeling models (Privacy / models) to assign automatic speakers.", "Blocked");
                    return;
                }
                await ProcessDiarizationAsync(job, chunk, lane, prior, cancellationToken);
                return;
            }
            if (job.ProviderId == "local-whisper" && providerOverride is null && WhisperModelPath is null && StartWhisperDownload())
            {
                Store.DeferJob(job, "Waiting for the Whisper model download to finish; transcription starts automatically.", TimeSpan.FromSeconds(60));
                if (WhisperModelPath is not null) Store.ReleaseProviderJobs("local-whisper");
                return;
            }
            // The GPU worker, when running, decodes without the CPU model.
            if (job.ProviderId == SherpaParakeetProvider.ProviderId && providerOverride is null && parakeetGpu is null)
            {
                if (settings.UseGpuParakeet == true && localGpuStart is null && GpuParakeetInstalled)
                    StartLocalGpu();
                if (settings.UseGpuParakeet == true && localGpuStart is { IsCompleted: false } && GpuParakeetInstalled)
                {
                    Store.DeferJob(job, "Loading Parakeet onto your GPU; transcription starts automatically.", TimeSpan.FromSeconds(15));
                    if (parakeetGpu is not null) Store.ReleaseProviderJobs(SherpaParakeetProvider.ProviderId);
                    return;
                }
                if (parakeetGpu is null && !ParakeetModelReady)
                {
                    if (modelSetup is { IsCompleted: false } || cpuParakeetSetup is { IsCompleted: false })
                    {
                        Store.DeferJob(job, "Waiting for the Parakeet model download to finish; transcription starts automatically.", TimeSpan.FromSeconds(60));
                        if (ParakeetModelReady || parakeetGpu is not null) Store.ReleaseProviderJobs(SherpaParakeetProvider.ProviderId);
                        return;
                    }
                    Store.FailJob(job, "The Parakeet model is not installed. Install it from Privacy / models (or choose Local Whisper); this audio is transcribed afterward.", "Blocked");
                    return;
                }
            }
            if (await IsSilentChunkAsync(chunk, cancellationToken))
            {
                var skipped = JsonSerializer.Serialize(new { Version = 1, Skipped = "silence", ChunkId = chunk.Id });
                Store.CompleteJob(job, [], skipped, "skipped:silence");
                return;
            }
            var provider = CreateProvider(job.ProviderId);
            var allChunks = Store.GetChunks(job.TrackId);
            var index = allChunks.ToList().FindIndex(item => item.Id == chunk.Id);
            if (index < 0) throw new InvalidDataException("The queued audio chunk is not retained.");
            workPath = Path.Combine(Store.GetSession(job.SessionId).Directory, "work", job.Id.ToString("N") + ".pcm16");
            var window = await RecognitionWindowBuilder.CreateAsync(chunk, index > 0 ? allChunks[index - 1] : null,
                index + 1 < allChunks.Count ? allChunks[index + 1] : null, provider.Descriptor.Timing == TimingGranularity.Word,
                workPath, cancellationToken);
            var echoReduced = false;
            if (EchoReferenceTrack(job) is { } referenceTrackId)
            {
                var reference = Store.GetChunks(referenceTrackId);
                if (!EchoReferenceReady(job, window, reference, referenceTrackId))
                {
                    Store.DeferJob(job, "Waiting for the matching speaker audio to remove its echo from the microphone.", TimeSpan.FromSeconds(5));
                    return;
                }
                echoReduced = await ReduceEchoAsync(window, allChunks, reference, cancellationToken);
            }
            var source = JsonSerializer.Deserialize<NormalizedChunk>(chunk.MetadataJson)
                ?? throw new InvalidDataException("Normalized source timing metadata is missing.");
            var request = new TranscriptionRequest(job.SessionId, job.TrackId, job.ChunkId, window.Path, window.SampleCount,
                job.Language, window.SessionStartTicks, window.CoreStartSample, window.CoreSampleCount,
                checked(chunk.StartSample - window.CoreStartSample),
                checked(source.SourceFrameOffset - Core.AudioTime.Scale(window.CoreStartSample, source.SourceFormat.SampleRate, 16000)));
            var result = NormalizeResult(await provider.TranscribeAsync(request, cancellationToken));
            // A recheck may already have sent audio to a hosted provider. Do not replay it for priority changes.
            lock (jobGate) speechLane.Interruptible = false;
            object? fallbackEvidence = null;
            string? fallbackNote = null;
            if (await RunConfidenceFallbackAsync(job, request, result, cancellationToken) is { } fallback)
            {
                var used = fallback.Result.Status != TranscriptionStatus.Partial;
                fallbackEvidence = new { fallback.Score, fallback.Threshold, Used = used, Local = result, Hosted = fallback.Result };
                if (used)
                {
                    provider = fallback.Provider;
                    result = fallback.Result;
                    fallbackNote = $"low-confidence fallback from local Whisper (score {fallback.Score:0.00} < {fallback.Threshold:0.00})";
                }
            }
            var evidence = JsonSerializer.Serialize(new { Version = 1, Request = request, Result = result, LowConfidenceFallback = fallbackEvidence });
            var modelIdentity = result.ObservedModel is { } observed ? "observed:" + observed : "advertised:" + provider.Descriptor.Model;
            Store.SaveRawAttempt(job, evidence, modelIdentity);
            if (result.Status == TranscriptionStatus.Partial)
                throw new TranscriptionProviderException(new(ProviderErrorCode.InvalidResponse,
                    "The provider returned partial audio coverage or invalid timing. Its raw response is retained; this chunk needs review or an explicit retry."));
            var provenance = $"{provider.Descriptor.Id}; advertised-model={provider.Descriptor.Model}; observed-model={result.ObservedModel ?? "not returned"}; " +
                $"track={job.TrackId:D}; normalized core={source.NormalizedStartSample}..{source.NormalizedEndSample} @16000Hz; " +
                $"native frames={source.SourceFrameOffset}..{source.SourceFrameOffset + source.SourceFrameCount} @{source.SourceFormat.SampleRate}Hz" +
                (fallbackNote is null ? "" : "; " + fallbackNote) +
                (echoReduced ? "; speaker echo removed (WebRTC AEC3)" : "");
            var turns = Store.GetTurns(job.TrackId, window.SessionStartTicks,
                window.SessionStartTicks + window.SampleCount * TimeSpan.TicksPerSecond / 16000L);
            IReadOnlyList<SegmentDraft> rows;
            if (result.Segments.All(segment => segment.Timing == TimingGranularity.Word && !segment.Words.IsDefaultOrEmpty))
                rows = TranscriptMerger.MergeWords(window, result.Segments.SelectMany(segment => segment.Words)
                    .Select(word => new RelativeRecognizedWord(word.Text, word.StartMilliseconds, word.EndMilliseconds)), turns, provenance);
            else
            {
                if (window.CoreStartSample != 0 || window.SampleCount != window.CoreSampleCount)
                    throw new TranscriptionProviderException(new(ProviderErrorCode.InvalidResponse,
                        "This response omitted usable word timing for overlapping context. Raw source audio is retained; choose a coarse-timed provider explicitly."));
                rows = TranscriptMerger.MergeSegments(window, result.Segments.Select(segment =>
                    new RelativeRecognizedSegment(segment.Text, segment.StartMilliseconds ?? 0,
                        segment.EndMilliseconds ?? (window.SampleCount * 1000L / 16000), segment.Timing.ToString())), turns, provenance);
            }
            Store.CompleteJob(job, rows, evidence, modelIdentity);
            if (!namedVoiceProgress.IsEmpty) LearnNamedVoices(job.SessionId);
            // Speaker analysis runs in its own lane; re-apply any turns it stored meanwhile to the new rows.
            RefreshSpeakerAssignments(job.SessionId, job.TrackId, chunk.StartTicks,
                chunk.StartTicks + chunk.SampleCount * TimeSpan.TicksPerSecond / 16000L);
            TranscriptChanged?.Invoke(job.SessionId);
            ScheduleAutoFill(job.SessionId);
            if (result.Status != TranscriptionStatus.Succeeded || !result.Diagnostics.IsDefaultOrEmpty)
                Notify($"{provider.Descriptor.Name}: {result.Status}. {string.Join("; ", result.Diagnostics.IsDefault ? [] : result.Diagnostics)}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Explicit pause and cancel already revoked the lease, so this cannot undo either choice.
            if (!job.Cloud && Volatile.Read(ref leaseLost) == 0)
                Store.DeferJob(job, "Interrupted; queued for later.", TimeSpan.Zero);
            else
                Store.FailJob(job, "Interrupted; the durable source remains available.",
                    shutdown.IsCancellationRequested || Volatile.Read(ref leaseLost) != 0 ? "Pending" : "Paused");
        }
        catch (TranscriptionProviderException error)
        {
            var retry = error.Error.IsTransient && job.Attempts < 3;
            var blocked = error.Error.Code is ProviderErrorCode.Authentication or ProviderErrorCode.PermissionDenied or
                ProviderErrorCode.QuotaExceeded or ProviderErrorCode.ConsentRequired or ProviderErrorCode.ModelUnavailable;
            Store.FailJob(job, error.Error.SafeMessage, retry ? "RetryWaiting" : blocked ? "Blocked" : "Failed",
                retry ? error.Error.RetryAfter ?? TimeSpan.FromSeconds(Math.Min(120, Math.Pow(2, job.Attempts) * 3 + Random.Shared.NextDouble())) : null);
            if (job.Cloud && error.Error.Code is ProviderErrorCode.Authentication or ProviderErrorCode.PermissionDenied or ProviderErrorCode.QuotaExceeded)
            {
                UpdateSettings(current => current with { CloudBlockReason = error.Error.SafeMessage });
                Store.BlockCloudJobs(error.Error.SafeMessage);
                Notify("NVIDIA work is suspended after an authentication, permission, or quota error. Resolve it, then explicitly Resume; no fallback provider was selected.", true);
            }
            Notify($"Transcription { (retry ? "will retry" : "needs attention") }: {error.Error.SafeMessage}", true);
        }
        catch (Exception error) when (IsOperational(error))
        {
            Store.FailJob(job, error.Message);
            Notify("Background job failed; retained audio is available: " + error.Message, error);
        }
        finally
        {
            await leaseLifetime.CancelAsync();
            await lease;
            if (workPath is not null && File.Exists(workPath)) File.Delete(workPath);
        }
    }

    private static TranscriptionResult NormalizeResult(TranscriptionResult result)
    {
        if (result.Segments.IsDefault)
            throw new TranscriptionProviderException(new(ProviderErrorCode.InvalidResponse, "The provider omitted its required segment collection."));
        return result with
        {
            Diagnostics = result.Diagnostics.IsDefault ? [] : result.Diagnostics,
            Segments = result.Segments.Select(segment => segment with
            {
                Words = segment.Words.IsDefault ? [] : segment.Words
            }).ToImmutableArray()
        };
    }

    /// <summary>
    /// When local Whisper is unsure about a chunk, the same audio is re-recognized by local Parakeet (on the GPU when it's
    /// running, else the CPU model), or else by hosted Parakeet if the session explicitly allows NVIDIA uploads.
    /// Any Parakeet failure keeps the local text.
    /// </summary>
    private async Task<(ITranscriptionProvider Provider, TranscriptionResult Result, double Score, double Threshold)?> RunConfidenceFallbackAsync(
        StoredJob job, TranscriptionRequest request, TranscriptionResult local, CancellationToken cancellationToken)
    {
        if (job.ProviderId != "local-whisper" || local.Status != TranscriptionStatus.Succeeded) return null;
        var threshold = settings.FallbackBelowConfidence ?? DefaultFallbackBelowConfidence;
        if (ChunkConfidence(local.Segments) is not { } score || score >= threshold) return null;
        ITranscriptionProvider target;
        if (providerOverride is null && (ParakeetModelReady || parakeetGpu is not null) && SherpaParakeetProvider.SupportsLanguage(job.Language))
            target = CreateProvider(SherpaParakeetProvider.ProviderId);
        else if (!HasNvidiaKey || fallbackSuspended is not null || settings.CloudBlockReason is not null ||
            !IsFallbackLanguage(job.Language) || !Store.GetSession(job.SessionId).CloudConsent) return null;
        else
        {
            lock (jobGate)
            {
                if (stopping) return null;
                cancellationToken.ThrowIfCancellationRequested();
                speechLane.HostedFallback = true;
            }
            target = CreateProvider(FallbackProviderId);
        }
        try { return (target, NormalizeResult(await target.TranscribeAsync(request, cancellationToken)), score, threshold); }
        catch (TranscriptionProviderException error)
        {
            if (!target.Descriptor.IsCloud)
                Notify("Local Parakeet failed for one chunk; local Whisper text is kept: " + error.Error.SafeMessage, true);
            else if (error.Error.Code is ProviderErrorCode.Authentication or ProviderErrorCode.PermissionDenied or ProviderErrorCode.QuotaExceeded)
            {
                fallbackSuspended = error.Error.SafeMessage;
                Notify("Hosted Parakeet fallback is off until the NVIDIA key is set again (" + error.Error.SafeMessage + "). Local Whisper text is kept.", true);
            }
            else Notify("Hosted Parakeet fallback failed for one chunk; local Whisper text is kept: " + error.Error.SafeMessage, true);
            return null;
        }
    }

    internal static double? ChunkConfidence(IReadOnlyList<TranscriptionSegment> segments)
    {
        // The least confident segment decides: one garbled phrase is enough to re-check the whole chunk.
        var scores = segments.Where(segment => !string.IsNullOrWhiteSpace(segment.Text) && segment.Confidence is not null)
            .Select(segment => segment.Confidence!.Value).ToArray();
        return scores.Length == 0 ? null : scores.Min();
    }

    private static bool IsFallbackLanguage(string language)
    {
        try { NvidiaModelCatalog.Get(FallbackProviderId).GetLocale(language); return true; }
        catch (ProviderException) { return false; }
    }

    private Guid? EchoReferenceTrack(StoredJob job)
    {
        var track = Store.GetTracks(job.SessionId).FirstOrDefault(item => item.Id == job.TrackId);
        if (track is not { Kind: "Microphone", MetadataJson: { } json }) return null;
        try { return JsonSerializer.Deserialize<MicrophoneOptions>(json)?.EchoReferenceTrackId; }
        catch (JsonException) { return null; }
    }

    private bool EchoReferenceReady(StoredJob job, RecognitionWindow window, IReadOnlyList<StoredAudioChunk> reference, Guid referenceTrackId)
    {
        // AEC needs speaker audio only up to (window end - acoustic delay), so a short missing tail is harmless.
        var needed = checked(window.SessionStartTicks + window.SampleCount * TimeSpan.TicksPerSecond / 16000L - 100 * TimeSpan.TicksPerMillisecond);
        if (reference.Any(item => item.StartTicks + item.SampleCount * TimeSpan.TicksPerSecond / 16000L >= needed)) return true;
        if (!captureFeeds.ContainsKey(referenceTrackId) && !mediaTasks.ContainsKey(job.SessionId)) return true;
        // Loopback produces no packets while nothing plays, so speaker audio still missing long after is silence.
        return RecordingSessionId == job.SessionId && recordingOffsetTicks + recordingClock.Elapsed.Ticks > needed + TimeSpan.FromSeconds(90).Ticks;
    }

    private async Task<bool> ReduceEchoAsync(RecognitionWindow window, IReadOnlyList<StoredAudioChunk> microphone,
        IReadOnlyList<StoredAudioChunk> reference, CancellationToken cancellationToken)
    {
        try { return await EchoReduction.ApplyAsync(window, microphone, reference, cancellationToken); }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or InvalidOperationException)
        {
            Notify("Echo reduction is unavailable; the microphone is transcribed without it: " + error.Message, error);
            return false;
        }
    }

    private SpeakerRegistrySnapshot LoadRegistry(Guid sessionId, out string? json)
    {
        json = Store.GetSpeakerRegistry(sessionId);
        var registry = json is null ? new SpeakerRegistrySnapshot(sessionId, 0, []) : CoreRegistrySerializer.Deserialize(json);
        var names = Store.GetSpeakers(sessionId).ToDictionary(speaker => speaker.Id, speaker => speaker.Name);
        return registry with
        {
            Speakers = registry.Speakers.Select(entry =>
            names.TryGetValue(entry.Identity.Id.ToString("D"), out var name)
                ? entry with { Identity = entry.Identity with { DisplayName = name } } : entry).ToImmutableArray()
        };
    }

    private async Task ProcessDiarizationAsync(StoredJob job, StoredAudioChunk chunk, JobLane lane, Task prior, CancellationToken cancellationToken)
    {
        var window = DiarizationWindow(job, chunk);
        var first = window[0];
        var source = JsonSerializer.Deserialize<NormalizedChunk>(first.MetadataJson)
            ?? throw new InvalidDataException("Normalized source timing metadata is missing.");
        var sampleCount = window.Sum(item => item.SampleCount);
        var startTicks = first.StartTicks;
        var endTicks = Math.Max(chunk.StartTicks + chunk.SampleCount * TimeSpan.TicksPerSecond / 16000L,
            startTicks + sampleCount * TimeSpan.TicksPerSecond / 16000L);
        var silent = true;
        foreach (var item in window) silent &= await IsSilentChunkAsync(item, cancellationToken);
        var audioPath = chunk.Path;
        string? workPath = null;
        var locked = false;
        try
        {
            if (!silent && window.Count > 1)
            {
                workPath = Path.Combine(Store.GetSession(job.SessionId).Directory, "work", job.Id.ToString("N") + ".speakers.pcm16");
                Directory.CreateDirectory(Path.GetDirectoryName(workPath)!);
                await using (var output = new FileStream(workPath, FileMode.Create, FileAccess.Write, FileShare.None, 65_536, true))
                    foreach (var item in window)
                    {
                        await using var input = new FileStream(item.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 65_536, true);
                        if (input.Length != item.SampleCount * 2L)
                            throw new InvalidDataException("A normalized chunk does not match its committed PCM16 sample count.");
                        await input.CopyToAsync(output, cancellationToken);
                    }
                audioPath = workPath;
            }
            var request = new DiarizationRequest(job.SessionId, job.TrackId, audioPath, sampleCount, startTicks,
                NormalizedStartSample: first.StartSample, SourceFrameOffset: source.SourceFrameOffset, SourceSampleRate: source.SourceFormat.SampleRate);
            SpeakerAnalysis? analysis = null;
            if (!silent && diarizationOverride is null)
            {
                analysis = await analysisCache.GetAsync(request, async () =>
                {
                    if (lane.WorkerSession != job.SessionId) await lane.ReleaseWorkerAsync();
                    lane.WorkerSession = job.SessionId;
                    lane.Worker ??= CreateSpeakerWorker(job.SessionId);
                    return await lane.Worker.AnalyzeAsync(request, cancellationToken);
                }, cancellationToken);
            }
            await prior.WaitAsync(cancellationToken);
            await registryGate.WaitAsync(cancellationToken);
            locked = true;
            var registry = LoadRegistry(job.SessionId, out var previous);
            if (silent)
            {
                Store.CompleteDiarizationJob(job, previous ?? CoreRegistrySerializer.Serialize(registry), [], [], startTicks, endTicks);
                return;
            }
            DiarizationResult result;
            if (analysis is not null)
            {
                result = SherpaDiarizationService.Match(request, registry, analysis, new(), cancellationToken);
                DiarizationWorkerProtocol.ValidateResult(result, request, registry.Revision);
            }
            else
            {
                await using var service = CreateDiarizer(job.SessionId);
                result = await service.DiarizeAsync(request, registry, cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            Store.SaveRawAttempt(job, JsonSerializer.Serialize(new
            {
                Version = 1,
                Source = source,
                WindowChunks = window.Select(item => item.Id),
                result.Turns,
                Diagnostics = result.Diagnostics.IsDefault ? [] : result.Diagnostics,
                SegmentationSha256 = DiarizationModels.SegmentationModelSha256,
                DiarizationModels.EmbeddingSha256
            }), "local:pyannote-segmentation-3.0+wespeaker-resnet34-lm");
            var turns = result.Turns.Select(turn => new StoredTurn(turn.TrackId, turn.StartTicks, turn.EndTicks,
                turn.SpeakerId?.ToString("D"), turn.Quality.HasFlag(SpeakerQualityFlags.Overlap),
                turn.SpeakerId is null || (turn.Quality & (SpeakerQualityFlags.Ambiguous | SpeakerQualityFlags.InsufficientEvidence)) != 0)).ToArray();
            var speakers = result.Registry.Speakers.Where(entry => entry.Identity.MergedIntoId is null)
                .Select(entry => new StoredSpeaker(entry.Identity.Id.ToString("D"),
                job.SessionId, entry.Identity.DisplayName, entry.Identity.ExternalParticipantId, "Local segmentation and speaker embeddings")).ToArray();
            if (!Store.CompleteDiarizationJob(job, CoreRegistrySerializer.Serialize(result.Registry), speakers, turns,
                    startTicks, endTicks))
            {
                Notify("Speaker result was superseded by a pause, cancellation, or expired lease; the source remains retained.");
                return;
            }
            RefreshSpeakerAssignments(job.SessionId, job.TrackId, startTicks, endTicks);
            IReadOnlyList<string> recognized = [];
            try
            {
                if (RememberVoices)
                    foreach (var speaker in Store.GetSpeakers(job.SessionId).Where(s => s.ParticipantId == PendingVoiceLink))
                        SyncVoiceLocked(job.SessionId, speaker.Id, renamed: false, force: false);
                recognized = RecognizeVoicesLocked(job.SessionId, force: false);
            }
            catch (Exception error) when (IsOperational(error)) { Notify("Matching remembered voices failed: " + error.Message, error); }
            TranscriptChanged?.Invoke(job.SessionId);
            ScheduleAutoFill(job.SessionId);
            if (recognized.Count > 0) Notify($"Recognized {string.Join(", ", recognized)} by voice from the voice library.");
            // Routine markers (algorithm version, short-tail padding, silence) are kept in the raw attempt, not announced.
            var notable = (result.Diagnostics.IsDefault ? [] : result.Diagnostics).Where(item => item != SherpaDiarizationService.AlgorithmVersion &&
                !item.StartsWith("ShortInputSilencePadded", StringComparison.Ordinal) && item != "NoSpeechDetected").ToArray();
            if (notable.Length > 0) Notify("Speaker analysis: " + string.Join("; ", notable));
        }
        finally
        {
            if (locked) registryGate.Release();
            if (workPath is not null && File.Exists(workPath)) File.Delete(workPath);
        }
    }

    // The job's chunk plus the contiguous preceding chunks that were queued without a speaker job of their own.
    private List<StoredAudioChunk> DiarizationWindow(StoredJob job, StoredAudioChunk chunk)
    {
        var chunks = Store.GetChunks(job.TrackId);
        var window = new List<StoredAudioChunk> { chunk };
        long total = chunk.SampleCount;
        var index = -1;
        for (var i = 0; i < chunks.Count; i++) if (chunks[i].Id == chunk.Id) { index = i; break; }
        for (var i = index - 1; i >= 0; i--)
        {
            var candidate = chunks[i];
            if (total + candidate.SampleCount > Pcm16Audio.MaximumSamples ||
                !RecognitionWindowBuilder.Adjacent(candidate, window[0]) || Store.HasJob(candidate.Id, DiarizationProvider))
                break;
            window.Insert(0, candidate);
            total += candidate.SampleCount;
        }
        return window;
    }

    private static async Task<bool> IsSilentChunkAsync(StoredAudioChunk chunk, CancellationToken cancellationToken)
    {
        // Invalid audio is left to the normal path, which reports it on the affected job.
        try { return Pcm16Audio.IsSilent(await Pcm16Audio.ReadAsync(chunk.Path, chunk.SampleCount, cancellationToken)); }
        catch (Exception error) when (error is InvalidDataException or IOException or ArgumentOutOfRangeException) { return false; }
    }

    private void RefreshSpeakerAssignments(Guid sessionId, Guid trackId, long startTicks, long endTicks)
    {
        TranscriptCursor? cursor = null;
        while (true)
        {
            var page = Store.GetTranscriptPage(sessionId, after: cursor, seekTicks: startTicks);
            var assignments = new List<(string SegmentId, string? SpeakerId, bool Uncertain)>();
            foreach (var row in page)
            {
                if (row.StartTicks >= endTicks) break;
                if (row.TrackId != trackId || row.Provenance.StartsWith("WebVTT ", StringComparison.Ordinal)) continue;
                var match = TranscriptMerger.MatchSpeaker(row.StartTicks, row.EndTicks,
                    Store.GetTurns(trackId, row.StartTicks, Math.Max(row.EndTicks, row.StartTicks + 1)));
                assignments.Add((row.Id, match.Speaker, match.Uncertain));
            }
            Store.ApplyAutomaticSpeakerAssignments(assignments);
            if (page.Count < 200 || page[^1].StartTicks >= endTicks) return;
            cursor = new(page[^1].StartTicks, page[^1].Id);
        }
    }

    private async Task RenewLeaseAsync(StoredJob job, Action leaseLost, CancellationToken cancellationToken)
    {
        try
        {
            var delay = TimeSpan.FromSeconds(30);
            while (true)
            {
                await Task.Delay(delay, cancellationToken);
                try
                {
                    if (!Store.TryRenewLease(job))
                    {
                        Notify("The active job lost its durable lease; inference is being canceled for safe replay.", true);
                        leaseLost();
                        return;
                    }
                    delay = TimeSpan.FromSeconds(30);
                }
                catch (Exception error) when (error is Microsoft.Data.Sqlite.SqliteException or IOException or UnauthorizedAccessException)
                {
                    Notify("Lease renewal is temporarily unavailable; retained audio is safe: " + error.Message, true);
                    delay = TimeSpan.FromSeconds(5);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private ITranscriptionProvider CreateProvider(string id)
    {
        var model = settings.WhisperModelPath;
        var useGpu = id == "local-whisper" && WhisperOnGpu;
        var cacheKey = id == "local-whisper" ? id + ":" + model + ":" + (useGpu ? "gpu" : "cpu") : id;
        if (providerCache.TryGetValue(cacheKey, out var existing)) return existing;
        if (id == "local-whisper")
        {
            foreach (var old in providerCache.Keys.Where(key => key.StartsWith("local-whisper:", StringComparison.Ordinal)).ToArray())
            {
                providerCache[old].DisposeAsync().AsTask().GetAwaiter().GetResult();
                providerCache.Remove(old);
            }
        }
        var provider = MakeProvider(id, model, useGpu);
        providerCache.Add(cacheKey, provider);
        return provider;
    }

    private ITranscriptionProvider MakeProvider(string id, string? model, bool useGpu)
    {
        if (providerOverride is not null) return providerOverride(id);
        if (id == "local-whisper")
        {
            if (string.IsNullOrWhiteSpace(model))
                throw new TranscriptionProviderException(new(ProviderErrorCode.ModelUnavailable,
                    "No local Whisper model is installed yet. Install the recommended model from Privacy / models; this audio is transcribed automatically afterward. No cloud fallback was used."));
            return new LocalWhisperProvider(model, useGpu);
        }
        if (id == SherpaParakeetProvider.ProviderId)
            return new SherpaParakeetProvider(ParakeetModelDirectory, gpu: () => parakeetGpu, gpuFailed: OnGpuFailed);
        return new NvidiaRivaProvider(NvidiaModelCatalog.Get(id), credentials, new ConsentReader(Store));
    }

    private ProviderOption RequireProvider(string id) => Providers.SingleOrDefault(provider => provider.Id == id)
        ?? throw new ArgumentException("Choose an available provider from the local catalog.");
    private static Core.NativeChunk DeserializeNative(string json) => JsonSerializer.Deserialize<Core.NativeChunk>(json)
        ?? throw new InvalidDataException("The native chunk manifest is invalid.");
    private static MediaCheckpoint ReadImport(StoredTrack track) => JsonSerializer.Deserialize<MediaCheckpoint>(track.MetadataJson ?? "")
        ?? throw new InvalidDataException("The managed import checkpoint is invalid.");
    private void Notify(string message, bool error = false)
    {
        AppLog.Write(error ? LogLevel.Error : LogLevel.Info, message, null);
        Notification?.Invoke(new(message, error));
    }

    private void Notify(string message, Exception exception)
    {
        AppLog.Error(message, exception);
        Notification?.Invoke(new(message, true));
    }
    private void UpdateSettings(Func<LocalSettings, LocalSettings> update)
    {
        lock (settingsGate)
        {
            var next = update(settings);
            var temporary = settingsPath + ".partial";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, next);
                    stream.Flush(true);
                }
                File.Move(temporary, settingsPath, true);
                settings = next;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
    private static bool IsOperational(Exception error) => error is IOException or InvalidDataException or UnauthorizedAccessException or
        InvalidOperationException or ArgumentException or JsonException or TimeoutException or
        Microsoft.Data.Sqlite.SqliteException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException;

    private static string? FindCheckout()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; depth < 10 && directory is not null; depth++, directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "SceneQuill.slnx"))) return directory.FullName;
        return null;
    }

    private IDiarizationService CreateDiarizer(Guid sessionId) => diarizationOverride?.Invoke() ?? CreateSpeakerWorker(sessionId);

    private WorkerDiarizationService CreateSpeakerWorker(Guid sessionId)
    {
        var (worker, host) = FindWorker();
        return new WorkerDiarizationService(worker, Path.Combine(Store.GetSession(sessionId).Directory, "workers"),
            DiarizationModelPaths.InDirectory(modelDirectory), dotnetHostPath: host);
    }

    private static (string Worker, string? Host) FindWorker()
    {
        var exe = OperatingSystem.IsWindows() ? ".exe" : "";
        var local = Path.Combine(AppContext.BaseDirectory, "SceneQuill.Worker" + exe);
        // Development builds copy the referenced worker's apphost without its assembly; only a complete worker is usable.
        if (File.Exists(local) && File.Exists(Path.Combine(AppContext.BaseDirectory, "SceneQuill.Worker.dll"))) return (local, null);
        var root = FindCheckout();
        if (root is not null)
        {
            var preferred = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase) ? "Release" : "Debug";
            foreach (var configuration in new[] { preferred, preferred == "Release" ? "Debug" : "Release" })
            {
                var candidate = Path.Combine(root, "src", "SceneQuill.Worker", "bin", configuration,
                    "net10.0", OperatingSystem.IsWindows() ? "win-x64" : "linux-x64", "SceneQuill.Worker.dll");
                var host = Path.Combine(root, ".tools", "dotnet", "dotnet" + exe);
                if (File.Exists(candidate) && File.Exists(host)) return (candidate, host);
            }
        }
        throw new FileNotFoundException("The local diarization worker is missing. Build or publish the complete application.");
    }

    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        disposed = true;
        stopping = true;
        try { await StopRecordingAsync(CancellationToken.None); }
        finally
        {
            try
            {
                Notify("Closing: saving unfinished local jobs for the next start.");
                CancelActiveJobs(lane => !lane.Cloud && !lane.HostedFallback);
                if (speechLane.Cloud || speechLane.HostedFallback)
                    await Task.WhenAny(scheduler, Task.Delay(TimeSpan.FromSeconds(65)));
                await shutdown.CancelAsync();
                wake.Release();
                await Task.WhenAll(scheduler, speakerScheduler);
                await Task.WhenAll(mediaTasks.Values);
                await Task.WhenAll(backgroundTasks.Values);
                if (modelSetup is { } setup) await Task.WhenAny(setup, Task.Delay(TimeSpan.FromSeconds(10)));
                if (localGpuStart is { } gpuStart) await Task.WhenAny(gpuStart, Task.Delay(TimeSpan.FromSeconds(10)));
            }
            finally
            {
                await shutdown.CancelAsync();
                try
                {
                    var cleanup = new List<Task> { playback.DisposeAsync().AsTask(), capture.DisposeAsync().AsTask() };
                    cleanup.AddRange(speakerLanes.Select(lane => lane.ReleaseWorkerAsync()));
                    analysisCache.Clear();
                    if (timelinePlayer is not null) cleanup.Add(timelinePlayer.DisposeAsync().AsTask());
                    cleanup.AddRange(providerCache.Values.Select(provider => provider.DisposeAsync().AsTask()));
                    if (Interlocked.Exchange(ref parakeetGpu, null) is { } gpu) cleanup.Add(gpu.DisposeAsync().AsTask());
                    await Task.WhenAll(cleanup);
                }
                finally
                {
                    credentials.Dispose();
                    autoFillPending.Clear();
                    foreach (var gate in fillGates.Values) gate.Dispose();
                    fillGates.Clear();
                    Store.CloseConnections();
                    libraryLock.Dispose();
                    shutdown.Dispose();
                }
            }
        }
    }

    private sealed record LocalSettings(string? WhisperModelPath, string? CloudBlockReason = null, double? FallbackBelowConfidence = null,
        bool? UseGpuParakeet = null, bool? RememberVoices = null, bool? VoiceLibraryBackfilled = null, bool? WhisperUseGpu = null);
    private sealed record MicrophoneOptions(Guid? EchoReferenceTrackId);
    // SessionOffsetTicks places an import that was merged into a later part of another session.
    private sealed record MediaCheckpoint(string SourcePath, int StreamIndex, ImportedMedia? Imported, long SessionOffsetTicks = 0);
    private sealed class CaptureFeed
    {
        public Channel<byte> Signals { get; } = Channel.CreateBounded<byte>(1);
        public Task Task { get; set; } = Task.CompletedTask;
    }
    private sealed class JobLane
    {
        public WorkerDiarizationService? Worker;
        public Guid? WorkerSession;

        public async Task ReleaseWorkerAsync()
        {
            if (Worker is not { } worker) return;
            Worker = null;
            WorkerSession = null;
            await worker.DisposeAsync();
        }

        public volatile Task? Task;
        public CancellationTokenSource? Cancellation;
        public volatile StoredJob? Job;
        public Guid? Session => Job?.SessionId;
        public bool Cloud => Job?.Cloud == true;
        public volatile bool HostedFallback;
        public bool Interruptible;
    }
    private sealed class WakeSignal
    {
        public SemaphoreSlim Speech { get; } = new(0);
        public SemaphoreSlim Speaker { get; } = new(0);
        public void Release()
        {
            // One pending signal per lane is enough, even after a long import.
            lock (this)
            {
                if (Speech.CurrentCount == 0) Speech.Release();
                if (Speaker.CurrentCount == 0) Speaker.Release();
            }
        }
    }
    private sealed class ConsentReader(LibraryStore store) : ICloudConsentStore
    {
        public Task<CloudConsent?> GetAsync(Guid sessionId, string providerId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var session = store.GetSession(sessionId);
            // A local-Whisper session's upload consent covers only the hosted low-confidence fallback route.
            var granted = session.CloudConsent && (session.ProviderId == providerId ||
                session.ProviderId == "local-whisper" && providerId == FallbackProviderId);
            return Task.FromResult<CloudConsent?>(new(sessionId, providerId,
                store.GetTracks(sessionId).Select(track => track.Id).ToImmutableArray(),
                granted ? ConsentState.Granted : ConsentState.NotGranted,
                DateTimeOffset.UtcNow, "nvidia-upload-disclosure-2026-09-11"));
        }
    }
}
