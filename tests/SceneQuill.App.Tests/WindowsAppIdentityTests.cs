using System.Runtime.InteropServices;
using Xunit;

namespace SceneQuill.App.Tests;

public sealed class WindowsAppIdentityTests
{
    [Fact]
    public void TaskbarIdentityIsSceneQuillEvenWhenHostedByAnotherExecutable()
    {
        if (!OperatingSystem.IsWindows()) return;

        WindowsAppIdentity.Configure();
        Assert.InRange(WindowsAppIdentity.RegisterTaskbarButtonCreated(), 0xC000u, 0xFFFFu);
        Marshal.ThrowExceptionForHR(GetCurrentProcessExplicitAppUserModelID(out var current));
        try { Assert.Equal("SceneQuill.App", Marshal.PtrToStringUni(current)); }
        finally { Marshal.FreeCoTaskMem(current); }
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int GetCurrentProcessExplicitAppUserModelID(out IntPtr appId);
}
