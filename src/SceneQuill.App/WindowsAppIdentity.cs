using System.Runtime.InteropServices;
using SceneQuill.Core;

namespace SceneQuill.App;

internal static class WindowsAppIdentity
{
    public static void Configure()
    {
        // Keep taskbar grouping tied to SceneQuill, not the legacy launcher or dotnet host.
        if (!OperatingSystem.IsWindows()) return;
        var result = SetCurrentProcessExplicitAppUserModelID("SceneQuill.App");
        if (result < 0) AppLog.Warn($"Windows taskbar identity unavailable (0x{result:X8}).");
    }

    public static uint RegisterTaskbarButtonCreated()
    {
        if (!OperatingSystem.IsWindows()) return 0;
        var message = RegisterWindowMessage("TaskbarButtonCreated");
        if (message == 0) AppLog.Warn($"Taskbar notification unavailable ({Marshal.GetLastWin32Error()}).");
        return message;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
}
