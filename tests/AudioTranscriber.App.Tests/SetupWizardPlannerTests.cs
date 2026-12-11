using AudioTranscriber.App;
using AudioTranscriber.Providers;
using Xunit;

namespace AudioTranscriber.App.Tests;

public sealed class SetupWizardPlannerTests
{
    [Fact]
    public void NvidiaGpuRecommendsGpuParakeetAndDiarization()
    {
        var profile = new HardwareProfile(
            "Test CPU",
            LogicalCores: 16,
            RamGb: 32,
            Gpus: [new GpuInfo("NVIDIA GeForce RTX 5060", 8, IsNvidia: true, CanRunParakeet: true, NvidiaIndex: 0)]);
        var plan = HardwareAdvisor.Plan(profile, localLlm: false);

        var steps = SetupWizardPlanner.BuildSteps(
            plan,
            vcRuntimeReady: true,
            gpuParakeetInstalled: false,
            cpuParakeetInstalled: false,
            diarizationInstalled: false,
            whisperInstalled: false,
            isWindows: true);

        var gpuStep = Assert.Single(steps, s => s.Id == SetupWizardPlanner.ParakeetGpuId);
        Assert.True(gpuStep.RecommendedByDefault);
        var cpuStep = Assert.Single(steps, s => s.Id == SetupWizardPlanner.ParakeetCpuId);
        Assert.False(cpuStep.RecommendedByDefault);
        var diarizationStep = Assert.Single(steps, s => s.Id == SetupWizardPlanner.DiarizationId);
        Assert.True(diarizationStep.RecommendedByDefault);
        var whisperStep = Assert.Single(steps, s => s.Id == SetupWizardPlanner.WhisperId);
        Assert.False(whisperStep.RecommendedByDefault);
        Assert.Contains("GPU via Vulkan", whisperStep.Description);
    }

    [Fact]
    public void NvidiaGpuWithLocalLlmKeepsGpuOptionVisibleAndRecommendsCpu()
    {
        var profile = new HardwareProfile(
            "Test CPU",
            LogicalCores: 24,
            RamGb: 31,
            Gpus: [new GpuInfo("NVIDIA GeForce RTX 5060 Laptop GPU", 8, IsNvidia: true, CanRunParakeet: true, NvidiaIndex: 0)]);
        var plan = HardwareAdvisor.Plan(profile, localLlm: true);

        var steps = SetupWizardPlanner.BuildSteps(
            plan,
            vcRuntimeReady: true,
            gpuParakeetInstalled: false,
            cpuParakeetInstalled: false,
            diarizationInstalled: false,
            whisperInstalled: false,
            isWindows: true);

        var gpuStep = Assert.Single(steps, s => s.Id == SetupWizardPlanner.ParakeetGpuId);
        Assert.False(gpuStep.RecommendedByDefault);
        var cpuStep = Assert.Single(steps, s => s.Id == SetupWizardPlanner.ParakeetCpuId);
        Assert.True(cpuStep.RecommendedByDefault);
    }

    [Fact]
    public void CpuOnlyPcRecommendsCpuParakeetAndDiarization()
    {
        var profile = new HardwareProfile("Laptop CPU", LogicalCores: 8, RamGb: 16, Gpus: []);
        var plan = HardwareAdvisor.Plan(profile, localLlm: false);

        var steps = SetupWizardPlanner.BuildSteps(
            plan,
            vcRuntimeReady: false,
            gpuParakeetInstalled: false,
            cpuParakeetInstalled: false,
            diarizationInstalled: false,
            whisperInstalled: false,
            isWindows: true);

        Assert.DoesNotContain(steps, s => s.Id == SetupWizardPlanner.ParakeetGpuId);
        Assert.True(Assert.Single(steps, s => s.Id == SetupWizardPlanner.VcRuntimeId).RecommendedByDefault);
        Assert.True(Assert.Single(steps, s => s.Id == SetupWizardPlanner.ParakeetCpuId).RecommendedByDefault);
        Assert.True(Assert.Single(steps, s => s.Id == SetupWizardPlanner.DiarizationId).RecommendedByDefault);
    }

    [Fact]
    public void NeedsAutomaticSetupIsFalseWhenCoreComponentsAreInstalled()
    {
        Assert.False(SetupWizardPlanner.NeedsAutomaticSetup(
            isWindows: true, vcRuntimeReady: true, gpuParakeetInstalled: true, cpuParakeetInstalled: false, diarizationInstalled: true));
        Assert.True(SetupWizardPlanner.NeedsAutomaticSetup(
            isWindows: true, vcRuntimeReady: true, gpuParakeetInstalled: true, cpuParakeetInstalled: false, diarizationInstalled: false));
        Assert.True(SetupWizardPlanner.NeedsAutomaticSetup(
            isWindows: true, vcRuntimeReady: false, gpuParakeetInstalled: true, cpuParakeetInstalled: false, diarizationInstalled: true));
    }
}
