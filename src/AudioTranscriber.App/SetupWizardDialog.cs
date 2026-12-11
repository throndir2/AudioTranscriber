using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using AudioTranscriber.Application;
using AudioTranscriber.Core;
using AudioTranscriber.Diarization;
using AudioTranscriber.Providers;

namespace AudioTranscriber.App;

internal static class SetupWizardDialog
{
    private sealed class StepRow
    {
        public required SetupStepSpec Spec { get; init; }
        public required CheckBox Check { get; init; }
        public required TextBlock Status { get; init; }
        public bool Succeeded { get; set; }
        public bool Failed { get; set; }
    }

    public static async Task<SetupWizardResult> ShowAsync(
        Window? owner,
        IAppController controller,
        HardwarePlan? plan,
        Prerequisites.Report prerequisites,
        bool isFirstRun,
        Action onProgressChanged)
    {
        var isWindows = OperatingSystem.IsWindows();
        var reserveGpuForLocalLlm = controller.LocalLlmExpected;
        var currentPlan = plan;

        var window = new Window
        {
            Title = isFirstRun ? "Welcome to AudioTranscriber — Setup" : "AudioTranscriber Setup Wizard",
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://AudioTranscriber.App/Assets/AppIcon.ico"))),
            Width = 680,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = owner is not null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            CanResize = false,
            ShowInTaskbar = owner is null,
            Background = Brush("WindowFill") ?? new SolidColorBrush(Color.Parse("#15110E")),
            Foreground = Brush("Ink") ?? new SolidColorBrush(Color.Parse("#EADFC8"))
        };

        var root = new StackPanel { Margin = new Thickness(24), Spacing = 12 };

        root.Children.Add(new TextBlock
        {
            Text = isFirstRun ? "Set up local transcription for this PC" : "Install or repair local models",
            FontSize = 18,
            FontWeight = FontWeight.SemiBold
        });

        string FormatRecommendLine(HardwarePlan? p) =>
            isWindows && p?.ParakeetOnGpu == true
                ? $"Smart recommendation: Parakeet TDT v3 on your {p.Gpu!.Name} plus local speaker labeling. Everything runs privately on this PC."
                : "Smart recommendation: Parakeet TDT v3 on CPU plus local speaker labeling. Everything runs privately on this PC.";

        var hardwareLine = currentPlan is not null
            ? $"Detected: {currentPlan.Hardware.Describe()}."
            : "Detected: Standard PC hardware.";
        var recommendText = new TextBlock
        {
            Text = FormatRecommendLine(currentPlan),
            Foreground = Brush("Muted"),
            TextWrapping = TextWrapping.Wrap
        };

        var hwCard = new Border
        {
            Classes = { "inset" },
            Padding = new Thickness(12, 10),
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = hardwareLine, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                    recommendText
                }
            }
        };
        root.Children.Add(hwCard);

        var externalApiRadio = new RadioButton
        {
            GroupName = "WizardLlmMode",
            Content = "External API (OpenRouter, NVIDIA, OpenAI, etc.) — leaves full GPU for transcription",
            IsChecked = !reserveGpuForLocalLlm
        };
        var localAiRadio = new RadioButton
        {
            GroupName = "WizardLlmMode",
            Content = "Local AI on this PC (Ollama / LM Studio) — reserves GPU memory for local AI first",
            IsChecked = reserveGpuForLocalLlm
        };
        var llmCard = new Border
        {
            Classes = { "inset" },
            Padding = new Thickness(12, 8),
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = "Where will you run AI summaries / templates?", FontWeight = FontWeight.SemiBold },
                    externalApiRadio,
                    localAiRadio
                }
            }
        };
        root.Children.Add(llmCard);

        var rows = new List<StepRow>();
        var listPanel = new StackPanel { Spacing = 8 };
        root.Children.Add(listPanel);

        var progressText = new TextBlock
        {
            Text = "Audio never leaves this PC. All downloads are SHA-256 verified.",
            Foreground = Brush("Muted"),
            TextWrapping = TextWrapping.Wrap
        };
        var progressBar = new ProgressBar
        {
            IsIndeterminate = true,
            Height = 6,
            IsVisible = false
        };
        root.Children.Add(progressText);
        root.Children.Add(progressBar);

        var skipButton = new Button { Content = isFirstRun ? "Skip for now" : "Close" };
        var installButton = new Button
        {
            Content = "Install selected",
            Classes = { "primary" },
            IsDefault = true
        };
        var cancelButton = new Button { Content = "Cancel download", IsVisible = false };

        var footer = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        var rightButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        rightButtons.Children.Add(cancelButton);
        rightButtons.Children.Add(installButton);
        DockPanel.SetDock(rightButtons, Dock.Right);
        footer.Children.Add(rightButtons);
        footer.Children.Add(skipButton);
        root.Children.Add(footer);

        window.Content = root;

        CancellationTokenSource? cts = null;
        var installing = false;
        var completed = false;
        var dismissed = false;
        var usedGpu = controller.GpuParakeetEnabled == true || controller.GpuParakeetInstalled;
        var whisperModelId = currentPlan?.WhisperModelId ?? LocalWhisperModelCatalog.Recommended.Id;

        void UpdateInstallLabel()
        {
            if (installing) return;
            var pending = rows.Count(r => !r.Succeeded && r.Check.IsChecked == true);
            var failed = rows.Count(r => r.Failed && r.Check.IsChecked == true);
            installButton.Content = failed > 0 ? "Retry failed" : pending > 0 ? "Install selected" : "Finish";
        }

        void RebuildSteps()
        {
            var steps = SetupWizardPlanner.BuildSteps(
                currentPlan,
                prerequisites.VcRuntimeReady,
                controller.GpuParakeetInstalled,
                controller.ParakeetModelReady,
                controller.DiarizationModelsReady,
                controller.WhisperModelPath is not null,
                isWindows);

            rows.Clear();
            listPanel.Children.Clear();
            foreach (var spec in steps)
            {
                var status = new TextBlock
                {
                    Text = spec.IsInstalled ? "✓ Installed" : spec.SizeLabel,
                    FontSize = 12,
                    FontWeight = spec.IsInstalled ? FontWeight.SemiBold : FontWeight.Normal,
                    Foreground = spec.IsInstalled ? Brush("Accent") ?? Brushes.LightGreen : Brush("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(12, 0, 0, 0)
                };

                var check = new CheckBox
                {
                    IsChecked = spec.IsInstalled || spec.RecommendedByDefault,
                    IsEnabled = !spec.IsInstalled,
                    VerticalAlignment = VerticalAlignment.Top
                };
                AutomationProperties.SetName(check, spec.Title);
                check.IsCheckedChanged += (_, _) => UpdateInstallLabel();

                var textStack = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = spec.Title, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                        new TextBlock { Text = spec.Description, FontSize = 12, Foreground = Brush("Muted"), TextWrapping = TextWrapping.Wrap }
                    }
                };

                var dock = new DockPanel();
                DockPanel.SetDock(status, Dock.Right);
                dock.Children.Add(status);
                dock.Children.Add(textStack);
                check.Content = dock;

                var rowBorder = new Border
                {
                    Classes = { "inset" },
                    Padding = new Thickness(10, 8),
                    Child = check
                };
                listPanel.Children.Add(rowBorder);
                rows.Add(new StepRow { Spec = spec, Check = check, Status = status, Succeeded = spec.IsInstalled });
            }

            recommendText.Text = FormatRecommendLine(currentPlan);
            whisperModelId = currentPlan?.WhisperModelId ?? LocalWhisperModelCatalog.Recommended.Id;
            progressText.Text = rows.All(r => r.Spec.IsInstalled || r.Check.IsChecked != true)
                ? "Everything recommended is already installed."
                : "Audio never leaves this PC. All downloads are SHA-256 verified.";
            UpdateInstallLabel();
        }

        RebuildSteps();

        void OnLlmModeChanged()
        {
            if (installing) return;
            var nextLocal = localAiRadio.IsChecked == true;
            if (nextLocal == reserveGpuForLocalLlm) return;
            reserveGpuForLocalLlm = nextLocal;
            controller.LocalLlmExpected = reserveGpuForLocalLlm;
            currentPlan = controller.HardwarePlan ?? (currentPlan is not null
                ? HardwareAdvisor.Plan(currentPlan.Hardware, reserveGpuForLocalLlm, parakeetGpuSupported: isWindows)
                : null);
            RebuildSteps();
            onProgressChanged();
        }

        externalApiRadio.IsCheckedChanged += (_, _) => OnLlmModeChanged();
        localAiRadio.IsCheckedChanged += (_, _) => OnLlmModeChanged();

        skipButton.Click += (_, _) =>
        {
            dismissed = true;
            window.Close();
        };

        cancelButton.Click += (_, _) => cts?.Cancel();

        window.Closing += (_, _) => cts?.Cancel();

        installButton.Click += async (_, _) =>
        {
            if (installing) return;
            var toRun = rows.Where(r => !r.Succeeded && r.Check.IsChecked == true).ToList();
            if (toRun.Count == 0)
            {
                completed = true;
                window.Close();
                return;
            }

            installing = true;
            cts = new CancellationTokenSource();
            var token = cts.Token;
            installButton.IsEnabled = false;
            skipButton.IsEnabled = false;
            externalApiRadio.IsEnabled = false;
            localAiRadio.IsEnabled = false;
            cancelButton.IsVisible = true;
            progressBar.IsVisible = true;
            foreach (var r in rows) r.Check.IsEnabled = false;

            var anyFailed = false;
            foreach (var row in toRun)
            {
                if (token.IsCancellationRequested) break;
                row.Failed = false;
                row.Status.Text = "Installing…";
                row.Status.Foreground = Brush("Accent") ?? Brushes.Gold;
                progressText.Text = $"Installing {row.Spec.Title}…";
                progressText.Foreground = Brush("Ink") ?? Brushes.White;

                var progress = new Progress<string>(msg =>
                    Dispatcher.UIThread.Post(() => progressText.Text = msg));

                try
                {
                    switch (row.Spec.Id)
                    {
                        case SetupWizardPlanner.VcRuntimeId:
                            await Prerequisites.InstallVcRuntimeAsync(progress, token);
                            break;
                        case SetupWizardPlanner.ParakeetGpuId:
                            await controller.InstallGpuParakeetAsync(progress, token);
                            usedGpu = true;
                            break;
                        case SetupWizardPlanner.ParakeetCpuId:
                            await controller.InstallParakeetModelAsync(progress, token);
                            break;
                        case SetupWizardPlanner.DiarizationId:
                            await controller.InstallDiarizationModelsAsync(progress, token);
                            break;
                        case SetupWizardPlanner.WhisperId:
                            await controller.InstallWhisperModelAsync(whisperModelId, progress, token);
                            break;
                    }
                    row.Succeeded = true;
                    row.Status.Text = "✓ Installed";
                    row.Status.Foreground = Brush("Accent") ?? Brushes.LightGreen;
                    onProgressChanged();
                }
                catch (OperationCanceledException)
                {
                    row.Status.Text = "Canceled";
                    row.Status.Foreground = Brush("Muted") ?? Brushes.Gray;
                    progressText.Text = "Installation canceled.";
                    anyFailed = true;
                    break;
                }
                catch (Exception ex)
                {
                    AppLog.Error($"Setup wizard step '{row.Spec.Id}' failed.", ex);
                    row.Failed = true;
                    row.Status.Text = "✗ Failed";
                    row.Status.Foreground = Brushes.IndianRed;
                    progressText.Text = $"{row.Spec.Title} failed: {ex.Message}";
                    progressText.Foreground = Brushes.IndianRed;
                    anyFailed = true;
                }
            }

            if (currentPlan is not null)
            {
                try { controller.SetWhisperGpu(currentPlan.WhisperOnGpu); }
                catch { }
            }
            if (!usedGpu && rows.Any(r => r.Spec.Id == SetupWizardPlanner.ParakeetCpuId && r.Succeeded) && controller.GpuParakeetEnabled is null)
            {
                try { controller.SetGpuParakeet(false); }
                catch { }
            }
            try { controller.RetryBlockedLocalWork(); }
            catch { }
            onProgressChanged();

            cts.Dispose();
            cts = null;
            installing = false;
            progressBar.IsVisible = false;
            cancelButton.IsVisible = false;
            installButton.IsEnabled = true;
            skipButton.IsEnabled = true;
            externalApiRadio.IsEnabled = true;
            localAiRadio.IsEnabled = true;
            foreach (var r in rows) r.Check.IsEnabled = !r.Succeeded;

            if (!anyFailed && !token.IsCancellationRequested)
            {
                completed = true;
                progressText.Text = "Setup complete! Local transcription and speaker labeling are ready.";
                progressText.Foreground = Brush("Accent") ?? Brushes.LightGreen;
                installButton.Content = "Finish";
            }
            else
            {
                UpdateInstallLabel();
            }
        };

        if (owner is not null) await window.ShowDialog(owner);
        else window.Show();

        return new SetupWizardResult(
            completed,
            dismissed,
            usedGpu,
            SherpaParakeetProvider.ProviderId,
            reserveGpuForLocalLlm);
    }

    private static IBrush? Brush(string key) =>
        Avalonia.Application.Current is { } app && app.TryFindResource(key, app.ActualThemeVariant, out var value)
            ? value as IBrush : null;
}
