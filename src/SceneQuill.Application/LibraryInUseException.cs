namespace SceneQuill.Application;

public sealed class LibraryInUseException(IOException innerException) : InvalidOperationException(
    "SceneQuill is already running with this library. Switch to its open window using the taskbar or Alt+Tab. " +
    "To restart, close that window first and wait for it to finish closing.", innerException);
