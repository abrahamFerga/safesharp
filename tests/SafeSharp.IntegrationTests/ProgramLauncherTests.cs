using System.Globalization;
using System.Runtime.Versioning;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// On Linux, .NET reports a process that signal N ended as 128 + N, the same as an exit with that status: SIGABRT and
/// <c>_exit(134)</c> are both 134, SIGSEGV and <c>exit(139)</c> both 139. Native programs therefore run through a launcher
/// that reports how they ended, and a signal N becomes the exit code -N, which no exit status can be (ADR-0015, step 9).
/// A child of .NET starts with SIGPIPE ignored, and a shell cannot change that, so no case here uses it.
/// </summary>
[SupportedOSPlatform("linux")]
public class ProgramLauncherTests
{
    public static TheoryData<string, int> Endings => new()
    {
        { "exit 0", 0 },
        { "exit 134", 134 },
        { "exit 139", 139 },
        { "exit 141", 141 },
        { "kill -ABRT $$", -6 },
        { "kill -SEGV $$", -11 },
        { "kill -TERM $$", -15 },
    };

    [Theory]
    [MemberData(nameof(Endings))]
    public void Native_programs_that_a_signal_ends_are_told_from_ones_that_exit(string command, int status)
    {
        HostTarget.RequireLinux("signals of Linux");
        using var directory = new TempDirectory();
        string program = Script(directory, $"echo start\n{command}\n");

        var run = NativeProgram.Execute(program);

        Assert.Equal((status, "start\n", "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
    }

    /// <summary>The program, a child of the launcher, ends with the launcher at the time limit.</summary>
    [Fact]
    public void A_program_that_runs_too_long_is_ended()
    {
        HostTarget.RequireLinux("processes of Linux");
        using var directory = new TempDirectory();
        string pidFile = directory.PathOf("pid");
        string program = Script(directory, $"echo $$ > '{pidFile}'\nexec sleep 1000\n");

        var run = NativeProgram.Execute(program, TimeSpan.FromSeconds(2));

        Assert.True(run.TimedOut);
        int pid = int.Parse(File.ReadAllText(pidFile).Trim(), CultureInfo.InvariantCulture);
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (Running(pid))
        {
            Assert.True(DateTime.UtcNow < deadline, $"process {pid} still runs after the time limit");
            Thread.Sleep(100);
        }
    }

    /// <summary>A program that cannot be started never yields a status.</summary>
    [Fact]
    public void A_program_that_cannot_be_started_fails_the_test()
    {
        HostTarget.RequireLinux("processes of Linux");
        using var directory = new TempDirectory();
        string missing = directory.PathOf("missing");

        var failure = Assert.ThrowsAny<Exception>(() => NativeProgram.Execute(missing));

        Assert.Contains(missing, failure.Message, StringComparison.Ordinal);
        Assert.Contains("No such file or directory", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>The launcher's own failure is in the report, so that it is never taken for a status of the program.</summary>
    [Fact]
    public void An_option_that_the_launcher_cannot_apply_is_reported()
    {
        HostTarget.RequireLinux("processes of Linux");
        using var directory = new TempDirectory();
        string report = directory.PathOf("report");
        string missing = directory.PathOf("missing/output");
        string program = Script(directory, "exit 0\n");

        var run = ProcessRunner.Run(ProgramLauncher.Executable, ["--report", report, "--output", missing, program], NativeProgram.TimeLimit);

        string[] lines = File.ReadAllLines(report);
        Assert.Equal((125, 3), (run.ExitCode, lines.Length));
        Assert.StartsWith("pid ", lines[0], StringComparison.Ordinal);
        Assert.Equal(("launcher: --output: No such file or directory", "exited 125"), (lines[1], lines[2]));
    }

    private static string Script(TempDirectory directory, string body)
    {
        string path = directory.Write("program", $"#!/bin/sh\n{body}");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    /// <summary>Whether the process exists and is not a zombie, from the state in /proc/[pid]/stat.</summary>
    private static bool Running(int pid)
    {
        try
        {
            string stat = File.ReadAllText($"/proc/{pid}/stat");
            return stat[(stat.LastIndexOf(')') + 2)..][0] != 'Z';
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }
}
