using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SafeSharp.Benchmarks;

/// <param name="Elapsed">From before the process was created until it ended, in milliseconds.</param>
/// <param name="PeakWorkingSet">In bytes.</param>
internal sealed record MeasuredRun(double Elapsed, long PeakWorkingSet, string Output);

/// <summary>Runs a program to its end and measures it from outside.</summary>
internal static class MeasuredProcess
{
    public const int ExpectedExitCode = 42;

    public static MeasuredRun Run(string executable, params string[] arguments)
    {
        var start = new ProcessStartInfo(executable, arguments) { RedirectStandardOutput = true, UseShellExecute = false };
        long started = Stopwatch.GetTimestamp();
        using var process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (process.ExitCode != ExpectedExitCode)
        {
            throw new InvalidOperationException($"{executable} {string.Join(' ', arguments)} exited with {process.ExitCode}: {output}");
        }

        // Process.PeakWorkingSet64 is not available after the end, but the handle still is.
        var counters = new MemoryCounters { Size = (uint)Marshal.SizeOf<MemoryCounters>() };
        if (!GetProcessMemoryInfo(process.SafeHandle.DangerousGetHandle(), ref counters, counters.Size))
        {
            throw new Win32Exception();
        }

        return new MeasuredRun(elapsed, (long)counters.PeakWorkingSetSize, output);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryCounters
    {
        public uint Size;
        public uint PageFaultCount;
        public nuint PeakWorkingSetSize;
        public nuint WorkingSetSize;
        public nuint QuotaPeakPagedPoolUsage;
        public nuint QuotaPagedPoolUsage;
        public nuint QuotaPeakNonPagedPoolUsage;
        public nuint QuotaNonPagedPoolUsage;
        public nuint PagefileUsage;
        public nuint PeakPagefileUsage;
    }

    [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessMemoryInfo(nint process, ref MemoryCounters counters, uint size);
}
