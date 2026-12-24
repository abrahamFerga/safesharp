using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SafeSharp.Benchmarks;

/// <param name="Elapsed">From before the process was created until it ended, in milliseconds.</param>
/// <param name="PeakWorkingSet">In bytes.</param>
internal sealed record MeasuredRun(double Elapsed, long PeakWorkingSet, string Output);

/// <summary>Runs a program to its end and measures it from outside.</summary>
internal static class MeasuredProcess
{
    public const int ExpectedExitCode = 42;

    /// <summary>
    /// Linux gives the peak memory of a process only to the parent that waits for it, and .NET waits itself. So a small C
    /// program starts the measured one, waits and writes the time and the memory into a file.
    /// </summary>
    private const string LinuxLauncher = """
        #define _GNU_SOURCE
        #include <fcntl.h>
        #include <stdio.h>
        #include <sys/resource.h>
        #include <sys/wait.h>
        #include <time.h>
        #include <unistd.h>

        static long long now(void)
        {
            struct timespec t;
            clock_gettime(CLOCK_MONOTONIC, &t);
            return t.tv_sec * 1000000000LL + t.tv_nsec;
        }

        /* launcher REPORT INPUT PROGRAM [ARGUMENTS] */
        int main(int count, char **arguments)
        {
            if (count < 4) return 125;
            int input = open(arguments[2], O_RDONLY | O_CLOEXEC);
            if (input < 0) return 125;
            long long start = now();
            pid_t child = vfork();
            if (child == 0)
            {
                if (dup2(input, 0) == 0) execv(arguments[3], arguments + 3);
                _exit(126);
            }
            int status;
            struct rusage usage;
            if (child < 0 || wait4(child, &status, 0, &usage) != child) return 125;
            long long end = now();
            FILE *report = fopen(arguments[1], "w");
            if (!report || fprintf(report, "%lld %ld\n", end - start, usage.ru_maxrss) < 0 || fclose(report)) return 125;
            return WIFEXITED(status) ? WEXITSTATUS(status) : 125;
        }
        """;

    private static readonly DirectoryInfo Folder = Directory.CreateTempSubdirectory("safesharp-measure-");
    private static readonly Lazy<string> Launcher = new(Compile);

    public static void DeleteFiles() => Folder.Delete(recursive: true);

    public static MeasuredRun Run(string executable, params string[] arguments) => Run(executable, arguments, null, ExpectedExitCode);

    /// <param name="input">A file for the standard input, or null for an empty one.</param>
    public static MeasuredRun Run(string executable, string[] arguments, string? input, int expectedExitCode)
    {
        bool isWindows = OperatingSystem.IsWindows();
        string measured = Path.Combine(Folder.FullName, "report");
        var start = isWindows
            ? new ProcessStartInfo(executable, arguments)
            : new ProcessStartInfo(Launcher.Value, [measured, input ?? "/dev/null", executable, .. arguments]);
        start.RedirectStandardOutput = true;
        start.RedirectStandardInput = isWindows;
        start.UseShellExecute = false;
        byte[] content = isWindows && input != null ? File.ReadAllBytes(input) : [];
        long started = Stopwatch.GetTimestamp();
        using var process = Process.Start(start)!;
        if (isWindows)
        {
            // The tool reads all of its input before it writes, so this cannot wait for itself.
            process.StandardInput.BaseStream.Write(content);
            process.StandardInput.Close();
        }

        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (process.ExitCode != expectedExitCode)
        {
            throw new InvalidOperationException($"{executable} {string.Join(' ', arguments)} exited with {process.ExitCode}: {output}");
        }

        if (isWindows)
        {
            return new MeasuredRun(elapsed, PeakOnWindows(process), output);
        }

        long[] numbers = [.. File.ReadAllText(measured).Split(' ').Select(n => long.Parse(n, CultureInfo.InvariantCulture))];
        return new MeasuredRun(numbers[0] / 1e6, numbers[1] * 1024, output);
    }

    private static string Compile()
    {
        string source = Path.Combine(Folder.FullName, "launcher.c");
        string launcher = Path.Combine(Folder.FullName, "launcher");
        File.WriteAllText(source, LinuxLauncher);
        using var gcc = Process.Start("gcc", ["-O2", "-Wall", "-o", launcher, source]);
        gcc.WaitForExit();
        return gcc.ExitCode == 0 ? launcher : throw new InvalidOperationException("gcc could not compile the launcher.");
    }

    private static long PeakOnWindows(Process process)
    {
        // Process.PeakWorkingSet64 is not available after the end, but the handle still is.
        var counters = new MemoryCounters { Size = (uint)Marshal.SizeOf<MemoryCounters>() };
        return GetProcessMemoryInfo(process.SafeHandle.DangerousGetHandle(), ref counters, counters.Size)
            ? (long)counters.PeakWorkingSetSize
            : throw new Win32Exception();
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
