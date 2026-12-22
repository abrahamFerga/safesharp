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

    /// <summary>
    /// SIGKILL may also be the launcher's own failure: its child ends itself with it when it cannot send why it failed. The
    /// tests expect no SIGKILL of a program, so it fails the test.
    /// </summary>
    [Fact]
    public void A_program_that_SIGKILL_ended_fails_the_test()
    {
        HostTarget.RequireLinux("signals of Linux");
        using var directory = new TempDirectory();
        string program = Script(directory, "kill -KILL $$\n");

        var failure = Assert.ThrowsAny<Exception>(() => NativeProgram.Execute(program));

        Assert.Contains("SIGKILL ended", failure.Message, StringComparison.Ordinal);
        Assert.Contains("signaled 9", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>The program, a child of the launcher, ends with the launcher at the time limit.</summary>
    [Fact]
    public void A_program_that_runs_too_long_is_ended()
    {
        HostTarget.RequireLinux("processes of Linux");
        using var directory = new TempDirectory();
        string pidFile = directory.PathOf("pid");
        string program = Script(directory, $"echo $$ > '{pidFile}'\nexec sleep 1000\n");

        var run = NativeProgram.Execute(program, TimeSpan.FromSeconds(5));

        Assert.True(run.TimedOut);
        string written = File.Exists(pidFile) ? File.ReadAllText(pidFile) : "";
        Assert.True(written.EndsWith('\n'), "the program did not start within the time limit; the machine may be too busy");
        int pid = int.Parse(written.Trim(), CultureInfo.InvariantCulture);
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

    /// <summary>
    /// The launcher's own failure ends the report with its reason instead of <c>exited N</c>, so that it is never taken for
    /// a status of the program: the checked heap's tests expect 125, the launcher's status for an option it cannot apply.
    /// </summary>
    [Fact]
    public void An_option_that_the_launcher_cannot_apply_is_reported()
    {
        HostTarget.RequireLinux("processes of Linux");
        using var directory = new TempDirectory();
        string missing = directory.PathOf("missing/output");
        string program = Script(directory, "exit 0\n");

        var (status, lines) = Launch(directory, ["--output", missing, program]);

        Assert.Equal((125, 2), (status, lines.Length));
        Assert.StartsWith("pid ", lines[0], StringComparison.Ordinal);
        Assert.Equal("launcher: --output: No such file or directory", lines[1]);
    }

    /// <summary>A long reason is cut, and the report holds only text.</summary>
    [Fact]
    public void A_long_reason_is_cut()
    {
        HostTarget.RequireLinux("processes of Linux");
        using var directory = new TempDirectory();
        string missing = directory.PathOf(string.Join('/', Enumerable.Repeat(new string('x', 99), 6)));

        var (status, lines) = Launch(directory, [missing]);

        Assert.Equal((126, 2), (status, lines.Length));
        Assert.StartsWith("pid ", lines[0], StringComparison.Ordinal);
        Assert.Equal($"launcher: {missing[..400]}: No such file or directory", lines[1]);
    }

    /// <summary>An output that the launcher opens after closing standard output is standard output, and stays open.</summary>
    [Fact]
    public void An_output_after_a_closed_output_stays_open()
    {
        HostTarget.RequireLinux("processes of Linux");
        using var directory = new TempDirectory();
        string output = directory.Write("output", "");
        string program = Script(directory, "echo written\n");

        var (status, lines) = Launch(directory, ["--close-output", "--output", output, program]);

        Assert.Equal((0, "exited 0", "written\n"), (status, lines[^1], File.ReadAllText(output)));
    }

    /// <summary>
    /// The launcher starts the program with execv, which searches no PATH and, with a working directory, would resolve a
    /// relative path elsewhere than the test means, so a program is named by its full path.
    /// </summary>
    [Fact]
    public void A_program_is_named_by_its_full_path()
    {
        HostTarget.RequireLinux("processes of Linux");

        var failure = Assert.ThrowsAny<Exception>(() => NativeProgram.Execute("program"));

        Assert.Contains("full path", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Runs the launcher with <c>--report</c> and the given arguments, and returns its status and the report.</summary>
    private static (int Status, string[] Lines) Launch(TempDirectory directory, string[] arguments)
    {
        string report = directory.PathOf($"report-{Guid.NewGuid():N}");
        var run = ProcessRunner.Run(ProgramLauncher.Executable, ["--report", report, .. arguments], NativeProgram.TimeLimit);
        Assert.False(run.TimedOut);
        byte[] bytes = File.ReadAllBytes(report);
        Assert.All(bytes, b => Assert.True(b is (byte)'\n' or >= 0x20 and < 0x7F, $"the report holds byte {b}"));
        return (run.ExitCode, File.ReadAllLines(report));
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
