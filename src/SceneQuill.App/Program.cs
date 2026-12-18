using Avalonia;
using System.Diagnostics;
using Avalonia.Fonts.Inter;
using Avalonia.X11;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Logging;
using SceneQuill.App.Mcp;
using SceneQuill.Application;

namespace SceneQuill.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            var options = StartupOptions.Parse(args);
            // Older updaters and shortcuts still start the original apphost. Keep stdio servers in-process.
            if (options.Mcp == McpMode.None && Environment.ProcessPath is { } path &&
                Path.GetFileName(path) is "AudioTranscriber.App.exe" or "AudioTranscriber.App")
            {
                var executable = OperatingSystem.IsWindows() ? "SceneQuill.App.exe" : "SceneQuill.App";
                var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, executable)) { UseShellExecute = false };
                foreach (var arg in args) start.ArgumentList.Add(arg);
                using var app = Process.Start(start) ?? throw new InvalidOperationException("Could not start SceneQuill.");
                if (!options.Smoke) return 0;
                app.WaitForExit();
                return app.ExitCode;
            }
            if (options.Mcp == McpMode.Desktop || options is { Mcp: McpMode.Headless, DataRootSpecified: true })
            {
                if (DesktopBridge.ForwardAsync(options.DataRoot, Console.OpenStandardInput(), Console.OpenStandardOutput(),
                    options.Mcp == McpMode.Desktop ? 3000 : 250).GetAwaiter().GetResult()) return 0;
                if (options.Mcp == McpMode.Desktop)
                {
                    Console.Error.WriteLine("No running SceneQuill desktop for this library.");
                    return 1;
                }
            }
            if (options.Mcp == McpMode.Headless) { AppDiagnostics.Start(options); return RunHeadlessMcpAsync(options).GetAwaiter().GetResult(); }
            if (options.Mcp == McpMode.Ui)
            {
                Console.Error.WriteLine("SceneQuill --mcp-ui moved to tools\\SceneQuill.UiMcp. Use scripts\\Start-Mcp.ps1 -Mode ui.");
                return 2;
            }
        }
        catch (ArgumentException error)
        {
            Console.Error.WriteLine(error.Message);
            return 2;
        }
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .With(new X11PlatformOptions { WmClass = "audiotranscriber" })
        .WithInterFont()
        .LogToTrace();

    private static async Task<int> RunHeadlessMcpAsync(StartupOptions options)
    {
        await using var controller = await Task.Run(() => new AppController(options.DataRoot));
        var tools = new HeadlessMcpTools(controller);
        await Task.Run(() => new McpStdioServer("audiotranscriber", HeadlessMcpTools.Instructions, tools.Tools)
            .RunAsync(Console.OpenStandardInput(), Console.OpenStandardOutput(), CancellationToken.None));
        return 0;
    }
}
