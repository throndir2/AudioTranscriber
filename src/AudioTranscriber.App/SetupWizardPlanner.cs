using AudioTranscriber.Diarization;
using AudioTranscriber.Providers;

namespace AudioTranscriber.App;

public sealed record SetupWizardResult(
    bool Completed,
    bool Dismissed,
    bool UsedGpuParakeet,
    string? RecommendedProviderId,
    bool ReserveGpuForLocalLlm = false);

public sealed record SetupStepSpec(
    string Id,
    string Title,
    string Description,
    string SizeLabel,
    bool IsInstalled,
    bool RecommendedByDefault,
    bool Required = false);

public static class SetupWizardPlanner
{
    public const string VcRuntimeId = "vc-runtime";
    public const string ParakeetGpuId = "parakeet-gpu";
    public const string ParakeetCpuId = "parakeet-cpu";
    public const string DiarizationId = "diarization";
    public const string WhisperId = "whisper";

    public static IReadOnlyList<SetupStepSpec> BuildSteps(
        HardwarePlan? plan,
        bool vcRuntimeReady,
        bool gpuParakeetInstalled,
        bool cpuParakeetInstalled,
        bool diarizationInstalled,
        bool whisperInstalled,
        bool isWindows)
    {
        var steps = new List<SetupStepSpec>();
        var cudaGpu = isWindows ? plan?.Hardware.Gpus.FirstOrDefault(g => g.CanRunParakeet) : null;
        var recommendGpu = isWindows && plan?.ParakeetOnGpu == true;
        var whisper = LocalWhisperModelCatalog.All.FirstOrDefault(m => m.Id == plan?.WhisperModelId)
                      ?? LocalWhisperModelCatalog.Recommended;

        if (isWindows)
        {
            steps.Add(new SetupStepSpec(
                VcRuntimeId,
                "Microsoft Visual C++ Runtime",
                "Required by local speech and speaker engines on Windows (asks for admin approval).",
                "~25 MB",
                vcRuntimeReady,
                RecommendedByDefault: !vcRuntimeReady,
                Required: true));
        }

        if (cudaGpu is not null)
        {
            steps.Add(new SetupStepSpec(
                ParakeetGpuId,
                $"Parakeet TDT v3 · NVIDIA GPU ({cudaGpu.Name})",
                recommendGpu
                    ? "Recommended for this PC: fast, private local transcription on your GPU (25 European languages). Includes CUDA runtime + model."
                    : $"Optional GPU acceleration ({plan?.ParakeetReason ?? "leaves less GPU memory for local AI"}). Includes CUDA runtime + model.",
                $"~{ParakeetGpuPackage.DownloadBytes / 1e9:0.0} GB",
                gpuParakeetInstalled,
                RecommendedByDefault: recommendGpu && !gpuParakeetInstalled));
        }

        steps.Add(new SetupStepSpec(
            ParakeetCpuId,
            "Parakeet TDT v3 · CPU",
            recommendGpu
                ? "Optional CPU fallback if you ever switch off GPU."
                : "Recommended for this PC: fast, private local transcription on CPU (25 European languages).",
            $"~{ParakeetModels.ArchiveBytes / 1_048_576:N0} MiB",
            cpuParakeetInstalled,
            RecommendedByDefault: !recommendGpu && !cpuParakeetInstalled));

        var diarizationMiB = (DiarizationModels.SegmentationArchiveBytes + DiarizationModels.EmbeddingBytes) / 1_048_576d;
        steps.Add(new SetupStepSpec(
            DiarizationId,
            "Speaker labeling (diarization) models",
            "Automatically separates and labels different speakers locally on this PC.",
            $"~{diarizationMiB:N0} MiB",
            diarizationInstalled,
            RecommendedByDefault: !diarizationInstalled));

        steps.Add(new SetupStepSpec(
            WhisperId,
            $"Whisper ({whisper.Id}) · Local (optional)",
            $"Optional fallback for languages outside Parakeet's 25 European languages (runs on {(plan?.WhisperOnGpu == false ? "CPU" : "GPU via Vulkan")}).",
            $"~{whisper.Bytes / 1_048_576d:N0} MiB",
            whisperInstalled,
            RecommendedByDefault: false));

        return steps;
    }

    public static bool NeedsAutomaticSetup(
        bool isWindows,
        bool vcRuntimeReady,
        bool gpuParakeetInstalled,
        bool cpuParakeetInstalled,
        bool diarizationInstalled) =>
        (isWindows && !vcRuntimeReady) ||
        (!gpuParakeetInstalled && !cpuParakeetInstalled) ||
        !diarizationInstalled;
}
