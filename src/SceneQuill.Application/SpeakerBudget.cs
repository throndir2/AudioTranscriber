using System.Runtime.InteropServices;
using SceneQuill.Providers;

namespace SceneQuill.Application;

internal sealed class SpeakerBudget
{
    private (ulong Idle, ulong Total)? previous;
    private long nextGpuCheck;
    private bool graphicsHeadroom;
    private int cpuBusy = 100;
    private long nextCpuCheck;
    private long spare;

    public async Task<int> LimitAsync(bool recording, bool transcribing, bool gpuActive, CancellationToken token)
    {
        if (recording) return 1;
        var now = Environment.TickCount64;
        if (now >= nextCpuCheck)
        {
            var sample = CpuTimes();
            cpuBusy = now - nextCpuCheck < 15000 && previous is { } last && sample is { } current &&
                current.Total > last.Total && current.Idle >= last.Idle
                ? 100 - (int)(100 * (current.Idle - last.Idle) / (current.Total - last.Total)) : 100;
            previous = sample;
            spare = AvailableMemory();
            nextCpuCheck = now + 1000;
        }
        if (gpuActive && now >= nextGpuCheck)
        {
            graphicsHeadroom = await GpuProbe.HasGraphicsHeadroomAsync(token);
            nextGpuCheck = now + 15000;
        }
        return Workers(Environment.ProcessorCount, cpuBusy, spare,
            recording, transcribing, gpuActive, graphicsHeadroom);
    }

    internal static int Workers(int processors, int busy, long spareBytes, bool recording, bool transcribing,
        bool gpuActive, bool graphicsHeadroom)
    {
        if (recording || busy >= 65 || spareBytes < 2L * 1024 * 1024 * 1024 || (transcribing && !gpuActive)) return 1;
        // Two inference threads per process. Leave at least two thirds of logical CPUs for other work.
        var limit = Math.Clamp(processors / 6, 1, 4);
        return busy >= 45 || (gpuActive && !graphicsHeadroom) || transcribing ? Math.Min(2, limit) : limit;
    }

    private static (ulong Idle, ulong Total)? CpuTimes()
    {
        if (OperatingSystem.IsWindows() && GetSystemTimes(out var idle, out var kernel, out var user))
            return (idle, kernel + user);
        if (OperatingSystem.IsLinux())
        {
            try
            {
                var fields = File.ReadLines("/proc/stat").FirstOrDefault()?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (fields is not { Length: >= 9 } || fields[0] != "cpu") return null;
                ulong total = 0, unused = 0;
                for (var i = 1; i <= 8; i++)
                {
                    if (!ulong.TryParse(fields[i], out var value)) return null;
                    total += value;
                    if (i == 4) unused = value;
                }
                return (unused, total);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
        }
        return null;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    private static long AvailableMemory()
    {
        if (OperatingSystem.IsWindows())
        {
            var status = new MemoryStatus { Length = Marshal.SizeOf<MemoryStatus>() };
            return GlobalMemoryStatusEx(ref status) ? status.AvailablePhysical : 0;
        }
        if (OperatingSystem.IsLinux())
        {
            try
            {
                var line = File.ReadLines("/proc/meminfo").FirstOrDefault(s => s.StartsWith("MemAvailable:", StringComparison.Ordinal));
                if (line?.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [_, var value, "kB"] &&
                    long.TryParse(value, out var kib)) return kib * 1024;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return 0; }
        }
        return 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public int Length, Load;
        public long TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, Extended;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
