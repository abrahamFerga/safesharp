using System.Diagnostics;
using System.Globalization;
using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The runtime on glibc of ADR-0015 where a program can meet what the other tests never show: a closed pipe while
/// SIGPIPE is at its default, a full non-blocking output, and every result of write, read and poll. The runtime and its
/// declarations are trusted code at the boundary to glibc.
/// </summary>
public class LinuxRuntimeTests
{
    /// <summary>Writes 1,100,000 bytes on Linux, much more than a pipe holds, then returns 3.</summary>
    private const string ManyLines = """
        using System;
        static class Program
        {
            static int Main()
            {
                for (int i = 0; i < 100000; i++)
                {
                    Console.WriteLine("0123456789");
                }

                return 3;
            }
        }
        """;

    /// <summary>The same lines, then a failure, whose message goes to the standard error.</summary>
    private const string ManyLinesThenFailure = """
        using System;
        static class Program
        {
            static int Divide(int a, int b) { return a / b; }
            static int Main()
            {
                for (int i = 0; i < 100000; i++)
                {
                    Console.WriteLine("0123456789");
                }

                return Divide(1, 0);
            }
        }
        """;

    /// <summary>The bit of SIGPIPE in SigIgn of /proc/[pid]/status.</summary>
    private const ulong BrokenPipeBit = 1ul << (LlvmRuntime.BrokenPipeSignal - 1);

    /// <summary>O_NONBLOCK in the flags of /proc/[pid]/fdinfo, which are octal.</summary>
    private const int NonBlocking = 0x800;

    public static TheoryData<int> Levels => [0, 3];

    /// <summary>
    /// .NET ignores SIGPIPE, so a write to a closed pipe fails and the program goes on. The tests inherit SIGPIPE
    /// ignored from .NET, which would hide a missing call of the runtime, so the launcher sets it to its default first.
    /// </summary>
    [Fact]
    public void Writing_to_a_closed_pipe_is_ignored_like_on_dotnet()
    {
        HostTarget.RequireLinux("Windows has no SIGPIPE");
        using var directory = new TempDirectory();
        string launcher = ProgramLauncher.Executable;

        // The control: at its default, SIGPIPE ends a program that goes on writing, which .NET reports as 128 + 13.
        Assert.Equal((141, "signaled 13", false, ""), WriteIntoClosedPipe(directory, launcher, "/usr/bin/yes"));

        foreach (string[] program in Programs(directory, ManyLines, managed: true))
        {
            Assert.Equal((3, "exited 3", true, ""), WriteIntoClosedPipe(directory, launcher, program));
        }
    }

    /// <summary>
    /// A failure still ends with its status if its message cannot be written. The launcher reports that the program
    /// exited with 134, which SIGABRT, also reported as 134, would not.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_failure_ends_with_its_status_when_the_standard_error_is_a_closed_pipe(int level)
    {
        HostTarget.RequireLinux("Windows has no SIGPIPE");
        using var directory = new TempDirectory();
        string executable = Native(directory, ManyLinesThenFailure, level);
        var report = new Report(directory);

        using var process = Start(ProgramLauncher.Executable, [.. report.Options, "--default-sigpipe", executable]);
        process.StandardError.Close();
        Assert.Equal("0123456789", process.StandardOutput.ReadLine());
        bool ignored = (Status(report.Pid, "SigIgn") & BrokenPipeBit) != 0;
        string rest = process.StandardOutput.ReadToEnd();

        Assert.Equal((LlvmEmitter.FailureStatus, "exited 134", true, 99_999 * 11), (process.Finish(), report.Ending, ignored, rest.Length));
    }

    /// <summary>
    /// The same for a program that fails before it writes to standard output: it must ignore SIGPIPE before its first
    /// write, which is the failure message. The launcher breaks the pipe before the program starts.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_failure_that_wrote_nothing_ends_with_its_status_when_the_standard_error_is_a_closed_pipe(int level)
    {
        HostTarget.RequireLinux("Windows has no SIGPIPE");
        using var directory = new TempDirectory();
        string executable = Native(directory, Failure, level);
        var report = new Report(directory);

        var (status, output, error) = Run(ProgramLauncher.Executable, [.. report.Options, "--default-sigpipe", "--broken-error", executable]);

        Assert.Equal((LlvmEmitter.FailureStatus, "exited 134", "", ""), (status, report.Ending, output, error));
    }

    /// <summary>
    /// If the standard output was left non-blocking, a full pipe makes write fail with EAGAIN. .NET then waits with poll
    /// and writes again, and so does the runtime. The reader is slow, so the pipe is full most of the time.
    /// </summary>
    [Fact]
    public void A_full_non_blocking_output_is_waited_for_like_on_dotnet()
    {
        HostTarget.RequireLinux("non-blocking descriptors and poll are of Linux");
        using var directory = new TempDirectory();
        string launcher = ProgramLauncher.Executable;
        string expected = string.Concat(Enumerable.Repeat("0123456789\n", 100_000));

        foreach (string[] program in Programs(directory, ManyLines, managed: true))
        {
            using var process = Start(launcher, ["--nonblocking-output", .. program]);
            var output = new StringBuilder();
            char[] buffer = new char[4096];
            int read = process.StandardOutput.Read(buffer);
            output.Append(buffer, 0, read);
            string flags = File.ReadAllLines($"/proc/{process.Id}/fdinfo/1").Single(l => l.StartsWith("flags:", StringComparison.Ordinal))[6..].Trim();
            Assert.True((Convert.ToInt32(flags, 8) & NonBlocking) != 0, $"the standard output is not non-blocking: {flags}");
            while ((read = process.StandardOutput.Read(buffer)) > 0)
            {
                output.Append(buffer, 0, read);
                Thread.Sleep(1);
            }

            string error = process.StandardError.ReadToEnd();
            Assert.Equal((3, expected.Length, ""), (process.Finish(), output.Length, error));
            Assert.Equal(expected, output.ToString());
        }
    }

    /// <summary>
    /// A reader that goes away while the program waits in poll for a full non-blocking output: poll reports an error on
    /// the descriptor, the next write fails with EPIPE, and the program goes on, as .NET does. The test waits until the
    /// thread that writes is in poll, system call 7 on x86-64, before it closes the pipe. That is the first thread of .NET,
    /// whose own threads wait in poll for other descriptors from the start, and the second thread of the native program,
    /// whose first thread waits for it.
    /// </summary>
    [Fact]
    public void A_reader_that_goes_away_during_poll_is_ignored_like_on_dotnet()
    {
        HostTarget.RequireLinux("non-blocking descriptors and poll are of Linux");
        using var directory = new TempDirectory();
        string launcher = ProgramLauncher.Executable;

        foreach (string[] program in Programs(directory, ManyLines, managed: true))
        {
            using var process = Start(launcher, ["--default-sigpipe", "--nonblocking-output", .. program]);
            Assert.NotNull(process.StandardOutput.ReadLine());
            var deadline = DateTime.UtcNow + NativeProgram.TimeLimit;
            while (!WriterInPoll(process.Id, managed: program[0] == ManagedOracle.DotNet))
            {
                Assert.True(DateTime.UtcNow < deadline, $"{program[0]} never waited in poll");
                Thread.Sleep(10);
            }

            process.StandardOutput.Close();
            string error = process.StandardError.ReadToEnd();
            Assert.Equal((3, ""), (process.Finish(), error));
        }
    }

    /// <summary>
    /// Whether the thread of the process that writes is in poll: the first thread of .NET, any other thread of the native
    /// program. A thread that runs reports "running" instead of a number. Reading the system call needs the access of a
    /// debugger, which a parent has unless the system restricts it further.
    /// </summary>
    private static bool WriterInPoll(int process, bool managed)
    {
        string tasks = $"/proc/{process}/task";
        Assert.True(Directory.Exists(tasks), $"process {process} ended before it waited in poll");
        return Directory.GetDirectories(tasks).Any(task =>
        {
            bool first = Path.GetFileName(task) == process.ToString(CultureInfo.InvariantCulture);
            try
            {
                return first == managed && File.ReadAllText($"{task}/syscall").StartsWith("7 ", StringComparison.Ordinal);
            }
            catch (UnauthorizedAccessException exception)
            {
                Assert.Fail($"this system does not let a parent read {task}/syscall: {exception.Message}");
                return false;
            }
            catch (IOException)
            {
                return false; // The thread has ended.
            }
        });
    }

    public static TheoryData<string[], string, string, string?, string> SystemErrors => new()
    {
        // Launcher options, program, the expected standard output, the exception of .NET, the message of the native program.
        // .NET reports EBADF as an UnauthorizedAccessException around an IOException, and EAGAIN as a sharing violation.
        // Without an exception, only the native program runs: when standard output or input is closed, the runtime of .NET
        // opens pipes of its own, which get the free descriptor. It then fails on writing to a pipe's read end. With standard
        // input closed, .NET 10 waited forever to read from such a pipe, and .NET 11.0.1 does not start (ADR-0019).
        { ["--output", "/dev/full"], Writer, "", "System.IO.IOException: No space left on device", CannotWrite },
        { ["--close-output"], Writer, "", null, CannotWrite },
        { ["--close-input"], WriteThenRead, "start ", null, CannotRead },
        { ["--close-output"], WriteAfterOpeningFile, "", null, CannotWrite },
        { ["--close-output"], WriteAfterListening, "", null, CannotWrite },
        { ["--input", "/"], WriteThenRead, "start ", "System.IO.IOException: Is a directory", CannotRead },
        { ["--nonblocking-input"], WriteThenRead, "start ", "System.IO.IOException: The process cannot access the file because it is being used by another process.", CannotRead },
        { ["--read-only-output", "/dev/null"], Writer, "", "System.UnauthorizedAccessException: Access to the path is denied.", CannotWrite },
        { ["--write-only-input", "/dev/null"], WriteThenRead, "start ", "System.UnauthorizedAccessException: Access to the path is denied.", CannotRead },
    };

    /// <summary>
    /// ADR-0019, on the real system: a full standard output (ENOSPC), a standard input that is a directory (EISDIR) or
    /// empty and non-blocking (EAGAIN), each opened in the wrong direction (EBADF), and, for the native program only, each
    /// closed (EBADF). Unlike .NET on Windows, .NET on Linux does not drop the output of an unusable handle; it throws. .NET writes what it wrote before and then ends with an
    /// unhandled exception and 134; the native program at O0 and O3 writes the same, then its message, and ends with 134.
    /// </summary>
    [Theory]
    [MemberData(nameof(SystemErrors))]
    public void Errors_of_the_system_end_the_program_like_on_dotnet(string[] options, string source, string output, string? exception, string message)
    {
        HostTarget.RequireLinux("the errors of glibc");
        using var directory = new TempDirectory();
        string launcher = ProgramLauncher.Executable;

        bool managed = exception != null;
        foreach (string[] program in Programs(directory, source, managed))
        {
            var report = new Report(directory);
            using var process = StartWithOpenInput(launcher, [.. report.Options, .. options, .. program]);
            string standardOutput = process.StandardOutput.ReadToEnd();
            string error = process.StandardError.ReadToEnd();
            int status = process.Finish();

            // .NET aborts; the native program exits by itself. Process.ExitCode reports both as 134.
            Assert.Equal((LlvmEmitter.FailureStatus, managed ? "signaled 6" : "exited 134", output), (status, report.Ending, standardOutput));
            if (managed)
            {
                Assert.StartsWith($"Unhandled exception. {exception}\n", error, StringComparison.Ordinal);
            }
            else
            {
                Assert.Equal(message, error);
            }

            managed = false;
        }
    }

    public static TheoryData<string, string, string, string, string, string, string, int> Scenarios => new()
    {
        // Program, results of write, of poll, of read, the calls, what reaches the standard output and error, status.
        // ADR-0019: errors other than EINTR, EAGAIN when writing, and EPIPE end the program with a message and 134, as an
        // IOException ends .NET. Bytes written before stay written. An error while writing a message is ignored.
        { Writer, "3,eintr,4", "", "", "write 1 10 -> 3|write 1 7 -> -1 eintr|write 1 7 -> 4|write 1 3 -> 3", "abcdefghij", "", 7 },
        { Writer, "eagain", "eintr,ready", "", "write 1 10 -> -1 eagain|poll 1 4 1 -1 -> -1 eintr|poll 1 4 1 -1 -> 1|write 1 10 -> 10", "abcdefghij", "", 7 },
        { Writer, "eagain,eagain", "", "", "write 1 10 -> -1 eagain|poll 1 4 1 -1 -> 1|write 1 10 -> -1 eagain|poll 1 4 1 -1 -> 1|write 1 10 -> 10", "abcdefghij", "", 7 },
        { Writer, "eagain", "einval", "", "write 1 10 -> -1 eagain|poll 1 4 1 -1 -> -1 einval|write 2 35 -> 35", "", CannotWrite, 134 },
        { Writer, "2,eio", "", "", "write 1 10 -> 2|write 1 8 -> -1 eio|write 2 35 -> 35", "ab", CannotWrite, 134 },
        { Writer, "2,zero", "", "", "write 1 10 -> 2|write 1 8 -> 0|write 2 35 -> 35", "ab", CannotWrite, 134 },
        { Writer, "eio,eio", "", "", "write 1 10 -> -1 eio|write 2 35 -> -1 eio", "", "", 134 },
        { Writer, "epipe", "", "", "write 1 10 -> -1 epipe", "", "", 7 },
        // One system call for each call of Console.Write, see ADR-0040.
        { LongWriter, "", "", "", "write 1 257 -> 257", LongText, "", 7 },
        { TwoWrites, "epipe", "", "", "write 1 3 -> -1 epipe|write 1 4 -> 4", "defg", "", 7 },
        { Failure, "5", "", "", "write 2 36 -> 5|write 2 31 -> 31", "", "safesharp: p.cs:1: division by zero\n", 134 },
        { Failure, "eio", "", "", "write 2 36 -> -1 eio", "", "", 134 },
        { Reader, "", "", "eintr", "read 0 4096 -> -1 eintr|read 0 4096 -> 2|write 1 3 -> 3|write 1 1 -> 1|write 1 3 -> 3", "120 121", "", 0 },
        { Reader, "", "", "eagain", "read 0 4096 -> -1 eagain|write 2 33 -> 33", "", CannotRead, 134 },
        { Reader, "", "", "eio", "read 0 4096 -> -1 eio|write 2 33 -> 33", "", CannotRead, 134 },
        { Reader, "", "", "zero,zero", "read 0 4096 -> 0|read 0 4096 -> 0|write 1 2 -> 2|write 1 1 -> 1|write 1 2 -> 2", "-1 -1", "", 0 },
        { WriteThenRead, "", "", "eio", "write 1 6 -> 6|read 0 4096 -> -1 eio|write 2 33 -> 33", "start ", CannotRead, 134 },
    };

    private const string CannotWrite = "safesharp: cannot write the output\n";

    private const string CannotRead = "safesharp: cannot read the input\n";

    private const string TwoWrites = "static class Program { static int Main() { System.Console.Write(\"abc\"); System.Console.Write(\"defg\"); return 7; } }";

    /// <summary>The file or socket does not become the closed standard output.</summary>
    private const string WriteAfterOpeningFile = """
        static class Program
        {
            static int Main()
            {
                using var file = SafeSharp.FileWriter.Create("/dev/null", out var error);
                if (file == null) return 1;
                System.Console.Write("a");
                return 2;
            }
        }
        """;

    private const string WriteAfterListening = """
        static class Program
        {
            static int Main()
            {
                using var listener = SafeSharp.Listener.Open(0, 1000, out var error);
                if (listener == null) return 1;
                System.Console.Write("a");
                return 2;
            }
        }
        """;

    private const string WriteThenRead = """
        static class Program
        {
            static int Main()
            {
                System.Console.Write("start ");
                int a = System.Console.Read();
                System.Console.Write(a);
                return 5;
            }
        }
        """;

    private const string Writer = "static class Program { static int Main() { System.Console.Write(\"abcdefghij\"); return 7; } }";

    /// <summary>One character more than the runtime's chunk of 256 bytes; 256 is no multiple of 26.</summary>
    private static readonly string LongText = string.Concat(Enumerable.Range(0, 257).Select(i => (char)('a' + i % 26)));

    private static readonly string LongWriter = $$"""static class Program { static int Main() { System.Console.Write("{{LongText}}"); return 7; } }""";

    private const string Failure = "static class Program { static int Divide(int a, int b) { return a / b; } static int Main() { return Divide(1, 0); } }";

    private const string Reader = """
        static class Program
        {
            static int Main()
            {
                int a = System.Console.Read();
                int b = System.Console.Read();
                System.Console.Write(a);
                System.Console.Write(' ');
                System.Console.Write(b);
                return 0;
            }
        }
        """;

    /// <summary>
    /// The runtime, linked with a fake of write, read, poll and __errno_location that returns what the scenario says
    /// and records every call: partial writes, EINTR, EAGAIN, other errors and a result of zero. Each call that the
    /// script does not mention does what glibc would do with the real descriptor. The input is "xy".
    /// </summary>
    [Theory]
    [MemberData(nameof(Scenarios))]
    public void The_runtime_handles_every_result_of_the_system(
        string source, string writes, string polls, string reads, string calls, string output, string error, int status)
    {
        HostTarget.RequireLinux("the fake replaces functions of glibc");
        foreach (int level in new[] { 0, 3 })
        {
            using var directory = new TempDirectory();
            string executable = LinkedWithFake(directory, source, level, FakeSystem);
            string log = directory.PathOf("calls.log");
            var report = new Report(directory);

            var run = ProcessRunner.Run(ProgramLauncher.Executable, [.. report.Options, executable], NativeProgram.TimeLimit, directory.Root, environment =>
            {
                environment["FAKE_WRITES"] = writes;
                environment["FAKE_POLLS"] = polls;
                environment["FAKE_READS"] = reads;
                environment["FAKE_LOG"] = log;
            }, input: "xy"u8.ToArray());

            // The calls first: a failure then shows them together with the status, even if the program crashed.
            string recorded = File.Exists(log) ? string.Join('|', File.ReadAllLines(log)) : "";
            Assert.Equal((calls, status, $"exited {status}", output, error, false), (recorded, run.ExitCode, report.Ending, run.StandardOutput, run.StandardError, run.TimedOut));
        }
    }

    /// <summary>Two strings are hashed, and the seed is taken once for both.</summary>
    private const string Hasher = """
        static class Program
        {
            static int Main()
            {
                System.Console.Write("a");
                var set = new System.Collections.Generic.HashSet<string> { "x", "y" };
                return set.Contains("x") ? 7 : 1;
            }
        }
        """;

    /// <summary>ADR-0033: the seed of the hashes of strings. A signal repeats the call; without a seed the program ends.</summary>
    [Theory]
    [InlineData("", "getrandom 0 8 -> 8", 7)]
    [InlineData("same", "getrandom 0 8 -> 8", 7)]
    [InlineData("eintr,eintr", "getrandom 0 8 -> -1 eintr|getrandom 0 8 -> -1 eintr|getrandom 0 8 -> 8", 7)]
    [InlineData("einval", "getrandom 0 8 -> -1 einval|write 2 35 -> 35", 134)]
    public void The_seed_of_hashes_is_taken_once_from_the_system(string randoms, string calls, int status)
    {
        HostTarget.RequireLinux("the fake replaces functions of glibc");
        foreach (int level in new[] { 0, 3 })
        {
            using var directory = new TempDirectory();
            string executable = LinkedWithFake(directory, Hasher, level, FakeSystem);
            string log = directory.PathOf("calls.log");

            var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit, directory.Root, environment =>
            {
                environment["FAKE_RANDOMS"] = randoms;
                environment["FAKE_LOG"] = log;
            });

            Assert.Equal(
                ("write 1 1 -> 1|" + calls, status, "a", status == 7 ? "" : "safesharp: cannot get random bytes\n"),
                (string.Join('|', File.ReadAllLines(log)), run.ExitCode, run.StandardOutput, run.StandardError));
        }
    }

    /// <summary>
    /// Recursion that needs much more than 1 MiB of stack at O0 and at O3, but less than 64 MiB. Each object is freed after
    /// the call, so that the optimizer cannot turn the recursion into a loop.
    /// </summary>
    private const string DeepRecursion = """
        sealed class Box { public int Value; }
        static class Program
        {
            static long Deep(int n, int end)
            {
                var box = new Box { Value = n };
                long below = n == end ? 0 : Deep(n + 1, end);
                return below + box.Value;
            }

            static int Main() { return (int)(Deep(0, 200000) % 97); }
        }
        """;

    /// <summary>
    /// ADR-0015, step 5: the program runs on a thread with a stack of 64 MiB, so the limit of the main thread, which
    /// ulimit -s sets, does not matter. The launcher lowers it to 1 MiB; the control shows that the limit is in force.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Programs_have_their_own_stack_whatever_the_limit_of_the_main_thread(int level)
    {
        HostTarget.RequireLinux("ulimit -s and threads of glibc");
        using var directory = new TempDirectory();
        string launcher = ProgramLauncher.Executable;

        using (var shell = Start(launcher, "--stack-limit", "1048576", "/bin/sh", "-c", "ulimit -s"))
        {
            Assert.Equal(("1024\n", 0), (shell.StandardOutput.ReadToEnd(), shell.Finish()));
        }

        using var process = Start(launcher, "--stack-limit", "1048576", Native(directory, DeepRecursion, level));
        string error = process.StandardError.ReadToEnd();
        Assert.Equal(((int)(200000L * 200001 / 2 % 97), ""), (process.Finish(), error));
    }

    /// <summary>
    /// A recursion whose frames hold a struct of 1,000 longs, about 8 KB each at O0, where the struct is not optimized
    /// away. The result depends on every level, so the recursion cannot become a loop; it wraps around, as C# does.
    /// </summary>
    private static string LargeFrames(int depth) => $$"""
        struct Large { public long {{string.Join(", ", Enumerable.Range(0, 1000).Select(i => $"F{i}"))}}; }
        static class Program
        {
            static long Down(long n, long end)
            {
                Large large = new Large();
                large.F0 = n;
                long below = n == end ? 0 : Down(n + 1, end);
                return below * 3 + large.F0;
            }

            static int Main() { return (int)(Down(0, {{depth}}) & 63); }
        }
        """;

    /// <summary>
    /// ADR-0015, step 5: the thread's stack is 64 MiB, the stack of Windows (ADR-0010). A frame takes 8,144 bytes at O0,
    /// so 64 MiB hold 8,240 of them, less what glibc keeps at the top of the stack; 8,238 run on this VM. 8,000 frames need
    /// some 62.1 MiB and must run; 8,500 need some 66.0 MiB, more than the stack, and reach the guard area.
    /// </summary>
    [Fact]
    public void The_program_thread_has_a_stack_of_64_MiB()
    {
        HostTarget.RequireLinux("the thread of the runtime on glibc");
        using var directory = new TempDirectory();
        long expected = 0;
        for (long n = 8000; n >= 0; n--)
        {
            expected = unchecked(expected * 3 + n);
        }

        string within = SafeSharpCli.Build(directory.Write("within.cs", LargeFrames(8000)), directory.PathOf("within"), 0);
        string beyond = SafeSharpCli.Build(directory.Write("beyond.cs", LargeFrames(8500)), directory.PathOf("beyond"), 0);

        Assert.Equal(((int)(expected & 63), "", ""), RunNative(within));
        Assert.Equal((HostTarget.StackExhaustion, "", ""), RunNative(beyond));
    }

    /// <summary>
    /// If the thread cannot start, here because the address space is too small for its stack, the program ends with a
    /// message and the status of a failure before any of its own code runs, instead of running on the main thread.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_program_whose_thread_cannot_start_ends_with_a_message(int level)
    {
        HostTarget.RequireLinux("threads of glibc");
        using var directory = new TempDirectory();
        string launcher = ProgramLauncher.Executable;
        string executable = Native(directory, Writer, level);

        // The control: with enough address space the program runs.
        Assert.Equal((7, "abcdefghij", ""), Run(launcher, "--address-space-limit", "1073741824", executable));
        var report = new Report(directory);
        Assert.Equal(
            (LlvmEmitter.FailureStatus, "", "safesharp: cannot start the main thread\n"),
            Run(launcher, [.. report.Options, "--address-space-limit", "33554432", executable]));
        Assert.Equal("exited 134", report.Ending);
    }

    /// <summary>100,000 small objects, a few MiB of heap.</summary>
    private const string ManyObjects = """
        sealed class Node { public int Value; public Node? Next; }
        static class Program
        {
            static int Main()
            {
                Node? head = null;
                for (int i = 0; i < 100000; i++) { head = new Node { Value = i, Next = head }; }
                long sum = 0;
                for (Node? node = head; node != null; node = node.Next) { sum += node.Value; }
                return (int)(sum % 251);
            }
        }
        """;

    /// <summary>
    /// The thread uses the heap of the first thread. Its own arena would first map 128 MiB without access, and under a
    /// lower limit glibc's malloc would fall back to a mapping for each object and soon fail: "out of memory" at 96 MiB,
    /// where the program needs a few MiB of heap besides its stack of 64 MiB.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Programs_that_allocate_need_no_address_space_beyond_their_stack_and_heap(int level)
    {
        HostTarget.RequireLinux("RLIMIT_AS and the arenas of glibc's malloc");
        using var directory = new TempDirectory();
        var report = new Report(directory);

        // The status, 131, is also SIGQUIT's 128 + 3, so the report must say that the program exited.
        Assert.Equal(
            ((int)(99999L * 100000 / 2 % 251), "", ""),
            Run(ProgramLauncher.Executable, [.. report.Options, "--address-space-limit", "100663296", Native(directory, ManyObjects, level)]));
        Assert.Equal("exited 131", report.Ending);
    }

    public static TheoryData<string, string, string, string, int> ThreadScenarios => new()
    {
        // The call that fails, the calls, what reaches the standard output and error, status.
        { "", "init -> 0|stack size 67108864 -> 0|guard size 65536 -> 0|create with stack 67108864 and guard 65536 -> 0|join -> 0", "abcdefghij", "", 7 },
        { "init", "init -> 22", "", StartFailure, LlvmEmitter.FailureStatus },
        { "stack size", "init -> 0|stack size 67108864 -> 22", "", StartFailure, LlvmEmitter.FailureStatus },
        { "guard size", "init -> 0|stack size 67108864 -> 0|guard size 65536 -> 22", "", StartFailure, LlvmEmitter.FailureStatus },
        { "create", "init -> 0|stack size 67108864 -> 0|guard size 65536 -> 0|create with stack 67108864 and guard 65536 -> 11", "", StartFailure, LlvmEmitter.FailureStatus },
        { "join", "init -> 0|stack size 67108864 -> 0|guard size 65536 -> 0|create with stack 67108864 and guard 65536 -> 0|join -> 22", "abcdefghij", StartFailure, LlvmEmitter.FailureStatus },
    };

    private const string StartFailure = "safesharp: cannot start the main thread\n";

    /// <summary>A program that allocates, so that main limits the heap to one arena before it starts the thread.</summary>
    private const string Allocator = """
        sealed class Box { public int Value; }
        static class Program
        {
            static int Main()
            {
                Box box = new Box { Value = 7 };
                System.Console.Write("abcdefghij");
                return box.Value;
            }
        }
        """;

    public static TheoryData<string, string, string, string, int> HeapScenarios => new()
    {
        // The call that fails, the calls, what reaches the standard output and error, status.
        { "", "mallopt -8 1 -> 1|init -> 0|stack size 67108864 -> 0|guard size 65536 -> 0|create with stack 67108864 and guard 65536 -> 0|join -> 0", "abcdefghij", "", 7 },
        { "mallopt", "mallopt -8 1 -> 0|init -> 0|stack size 67108864 -> 0|guard size 65536 -> 0|create with stack 67108864 and guard 65536 -> 0|join -> 0", "abcdefghij", "", 7 },
    };

    /// <summary>
    /// A program that allocates asks glibc for one arena (M_ARENA_MAX, -8) before the thread starts. mallopt returns 0 if
    /// the allocator does not know the option; the program then goes on with the arenas that it has (ADR-0029, 2.15).
    /// </summary>
    [Theory]
    [MemberData(nameof(HeapScenarios))]
    public void The_heap_is_limited_before_the_thread_starts(string failing, string calls, string output, string error, int status)
    {
        HostTarget.RequireLinux("the fake replaces functions of glibc");
        foreach (int level in new[] { 0, 3 })
        {
            using var directory = new TempDirectory();
            string executable = LinkedWithFake(directory, Allocator, level, FakeThreads);
            string log = directory.PathOf("calls.log");
            var report = new Report(directory);

            var run = ProcessRunner.Run(ProgramLauncher.Executable, [.. report.Options, executable], NativeProgram.TimeLimit, directory.Root, environment =>
            {
                environment["FAKE_FAIL"] = failing;
                environment["FAKE_LOG"] = log;
            });

            Assert.Equal((status, $"exited {status}", output, error, false), (run.ExitCode, report.Ending, run.StandardOutput, run.StandardError, run.TimedOut));
            Assert.Equal(calls.Split('|'), File.ReadAllLines(log));
        }
    }

    /// <summary>
    /// The runtime, linked with fakes of the functions of glibc that start the thread. They do what glibc does, unless the
    /// scenario makes one of them fail, and record the sizes in the attributes that the thread is created with.
    /// </summary>
    [Theory]
    [MemberData(nameof(ThreadScenarios))]
    public void The_thread_is_started_and_awaited_with_every_result_of_the_system(string failing, string calls, string output, string error, int status)
    {
        HostTarget.RequireLinux("the fake replaces functions of glibc");
        foreach (int level in new[] { 0, 3 })
        {
            using var directory = new TempDirectory();
            string executable = LinkedWithFake(directory, Writer, level, FakeThreads);
            string log = directory.PathOf("calls.log");
            var report = new Report(directory);

            var run = ProcessRunner.Run(ProgramLauncher.Executable, [.. report.Options, executable], NativeProgram.TimeLimit, directory.Root, environment =>
            {
                environment["FAKE_FAIL"] = failing;
                environment["FAKE_LOG"] = log;
            });

            Assert.Equal((status, $"exited {status}", output, error, false), (run.ExitCode, report.Ending, run.StandardOutput, run.StandardError, run.TimedOut));
            Assert.Equal(calls.Split('|'), File.ReadAllLines(log));
        }
    }

    private static (int, string, string) Run(string program, params string[] arguments)
    {
        using var process = Start(program, arguments);
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        return (process.Finish(), output, error);
    }

    /// <summary>
    /// Each declaration and constant of the runtime, against the C headers of the system: the C compiler must accept
    /// each declared function as a pointer of the declared type, with every warning an error, and each constant must have
    /// the runtime's value. An i64 is long or unsigned long, which have 64 bits on x86-64 Linux.
    /// </summary>
    [Fact]
    public void Declarations_and_constants_match_the_c_headers_of_the_system()
    {
        HostTarget.RequireLinux("the headers are those of glibc");
        var functions = new Dictionary<string, string>
        {
            ["declare ptr @calloc(i64, i64)"] = "void *(*const c_calloc)(unsigned long, unsigned long) = calloc;",
            ["declare void @free(ptr)"] = "void (*const c_free)(void *) = free;",
            ["declare void @_exit(i32)"] = "void (*const c_exit)(int) = _exit;",
            ["declare i64 @write(i32, ptr, i64)"] = "long (*const c_write)(int, const void *, unsigned long) = write;",
            ["declare i64 @read(i32, ptr, i64)"] = "long (*const c_read)(int, void *, unsigned long) = read;",
            ["declare i32 @open(ptr, i32, ...)"] = "int (*const c_open)(const char *, int, ...) = open;",
            ["declare i32 @close(i32)"] = "int (*const c_close)(int) = close;",
            ["declare i64 @send(i32, ptr, i64, i32)"] = "ssize_t (*const c_send)(int, const void *, size_t, int) = send;",
            ["declare i32 @flock(i32, i32)"] = "int (*const c_flock)(int, int) = flock;",
            ["declare i32 @ftruncate(i32, i64)"] = "int (*const c_ftruncate)(int, long) = ftruncate;",
            ["declare i32 @socket(i32, i32, i32)"] = "int (*const c_socket)(int, int, int) = socket;",
            ["declare i32 @setsockopt(i32, i32, i32, ptr, i32)"] = "int (*const c_setsockopt)(int, int, int, const void *, unsigned int) = setsockopt;",
            ["declare i32 @bind(i32, ptr, i32)"] = "int (*const c_bind)(int, const struct sockaddr *, unsigned int) = bind;",
            ["declare i32 @listen(i32, i32)"] = "int (*const c_listen)(int, int) = listen;",
            ["declare i32 @getsockname(i32, ptr, ptr)"] = "int (*const c_getsockname)(int, struct sockaddr *restrict, unsigned int *restrict) = getsockname;",
            ["declare i32 @accept4(i32, ptr, ptr, i32)"] = "int (*const c_accept4)(void) = check_accept4;",
            ["declare i32 @connect(i32, ptr, i32)"] = "int (*const c_connect)(int, const struct sockaddr *, unsigned int) = connect;",
            ["declare i32 @shutdown(i32, i32)"] = "int (*const c_shutdown)(int, int) = shutdown;",
            ["declare ptr @signal(i32, ptr)"] = "void (*(*const c_signal)(int, void (*)(int)))(int) = signal;",
            ["declare ptr @__errno_location()"] = "int *(*const c_errno_location)(void) = __errno_location;",
            ["declare i32 @poll(ptr, i64, i32)"] = "int (*const c_poll)(struct pollfd *, unsigned long, int) = poll;",
            ["declare i64 @getrandom(ptr, i64, i32)"] = "long (*const c_getrandom)(void *, unsigned long, unsigned int) = getrandom;",
            ["declare i32 @clock_gettime(i32, ptr)"] = "int (*const c_clock_gettime)(int, struct timespec *) = clock_gettime;",
            ["declare i32 @sched_getaffinity(i32, i64, ptr)"] = "int (*const c_getaffinity)(void) = check_getaffinity;",
            ["declare i32 @mallopt(i32, i32)"] = "int (*const c_mallopt)(int, int) = mallopt;",
            ["declare i32 @pthread_attr_init(ptr)"] = "int (*const c_attr_init)(pthread_attr_t *) = pthread_attr_init;",
            ["declare i32 @pthread_attr_setstacksize(ptr, i64)"] = "int (*const c_attr_setstacksize)(pthread_attr_t *, unsigned long) = pthread_attr_setstacksize;",
            ["declare i32 @pthread_attr_setguardsize(ptr, i64)"] = "int (*const c_attr_setguardsize)(pthread_attr_t *, unsigned long) = pthread_attr_setguardsize;",
            ["declare i32 @pthread_create(ptr, ptr, ptr, ptr)"] = "int (*const c_create)(unsigned long *, const pthread_attr_t *, void *(*)(void *), void *) = pthread_create;",
            ["declare i32 @pthread_join(i64, ptr)"] = "int (*const c_join)(unsigned long, void **) = pthread_join;",
            ["declare i32 @pause()"] = "int (*const c_pause)(void) = pause;",
            ["declare i32 @pthread_mutex_lock(ptr)"] = "int (*const c_mutex_lock)(pthread_mutex_t *) = pthread_mutex_lock;",
            ["declare i32 @pthread_mutex_unlock(ptr)"] = "int (*const c_mutex_unlock)(pthread_mutex_t *) = pthread_mutex_unlock;",
            ["declare i64 @pthread_self()"] = "pthread_t (*const c_self)(void) = pthread_self;",
            ["declare i32 @pthread_cond_wait(ptr, ptr)"] = "int (*const c_cond_wait)(pthread_cond_t *restrict, pthread_mutex_t *restrict) = pthread_cond_wait;",
            ["declare i32 @pthread_cond_broadcast(ptr)"] = "int (*const c_cond_broadcast)(pthread_cond_t *) = pthread_cond_broadcast;",
        };
        var runtime = new LlvmRuntime(NativeTarget.LinuxX64);
        foreach (string name in LlvmRuntime.Names(NativeTarget.LinuxX64))
        {
            runtime.Use(name);
        }

        var module = new StringBuilder();
        runtime.Emit(module);
        Assert.Equal(
            functions.Keys.Order(StringComparer.Ordinal),
            module.ToString().Split('\n').Where(l => l.StartsWith("declare ", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.Equal("{ i32, i16, i16 }", LlvmRuntime.PollRequest);

        using var directory = new TempDirectory();
        string code = directory.Write("abi.c", $$"""
            #include <errno.h>
            #include <fcntl.h>
            #include <malloc.h>
            #include <poll.h>
            #include <netinet/in.h>
            #include <netinet/tcp.h>
            #include <pthread.h>
            #include <signal.h>
            #include <stddef.h>
            #include <stdlib.h>
            #include <string.h>
            #include <sys/file.h>
            #include <sys/random.h>
            #include <sys/socket.h>
            #include <sys/time.h>
            #include <time.h>
            #include <unistd.h>

            int check_accept4(void);
            int check_getaffinity(void);
            {{string.Join("\n", functions.Values.Select(f => "static " + f))}}

            _Static_assert(EINTR == {{LlvmRuntime.Interrupted}}, "EINTR");
            _Static_assert(EAGAIN == {{LlvmRuntime.TryAgain}} && EWOULDBLOCK == EAGAIN, "EAGAIN");
            _Static_assert(EISDIR == {{LlvmRuntime.IsFolder}} && EINVAL == {{LlvmRuntime.InvalidArgument}}, "EISDIR, EINVAL");
            _Static_assert((O_RDONLY | O_CLOEXEC) == {{LlvmRuntime.OpenExisting}}, "O_RDONLY");
            _Static_assert((O_WRONLY | O_CREAT | O_CLOEXEC) == {{LlvmRuntime.OpenNew}}, "O_WRONLY");
            _Static_assert(MSG_DONTWAIT == {{LlvmRuntime.DoNotWait}} && ENOTSOCK == {{LlvmRuntime.NoSocket}}, "MSG_DONTWAIT and ENOTSOCK");
            _Static_assert(0666 == {{LlvmRuntime.NewFileMode}} && (LOCK_SH | LOCK_NB) == {{LlvmRuntime.SharedLock}}, "LOCK_SH");
            _Static_assert(ENOENT == 2 && ENOTDIR == 20 && EPERM == 1 && EBADF == 9 && EACCES == 13 && ECONNRESET == 104, "SafeSharp.Library.Paths");
            _Static_assert(AF_INET == {{LlvmRuntime.InternetFamily}} && SOCK_STREAM == {{LlvmRuntime.StreamSocket}} && IPPROTO_TCP == {{LlvmRuntime.TcpProtocol}} && TCP_NODELAY == {{LlvmRuntime.NoDelay}}, "TCP");
            _Static_assert(SOCK_CLOEXEC == {{LlvmRuntime.CloseOnExecute}} && (SOCK_STREAM | SOCK_CLOEXEC) == {{LlvmRuntime.ClosedSocketType}}, "SOCK_CLOEXEC");
            _Static_assert(SOL_SOCKET == {{LlvmRuntime.SocketLevel}} && SO_REUSEADDR == {{LlvmRuntime.ReuseAddress}}, "SO_REUSEADDR");
            _Static_assert(SO_RCVTIMEO == {{LlvmRuntime.ReceiveTimeLimit}} && SO_SNDTIMEO == {{LlvmRuntime.SendTimeLimit}}, "SO_RCVTIMEO");
            _Static_assert(ECONNABORTED == {{LlvmRuntime.ConnectionAborted}} && EADDRINUSE == 98 && ETIMEDOUT == 110 && ENOTCONN == 107, "SafeSharp.Library.SocketErrors");
            _Static_assert(sizeof(struct timeval) == 16 && offsetof(struct timeval, tv_usec) == 8, "struct timeval");
            _Static_assert(sizeof(struct sockaddr_in) == 16 && offsetof(struct sockaddr_in, sin_port) == 2 && offsetof(struct sockaddr_in, sin_addr) == 4, "struct sockaddr_in");
            _Static_assert(SHUT_WR == {{LlvmRuntime.StopWriting}}, "SHUT_WR");
            _Static_assert(ENETDOWN == 100 && ENETUNREACH == 101 && EHOSTDOWN == 112 && EHOSTUNREACH == 113 && ECONNREFUSED == 111 && EADDRNOTAVAIL == 99
                && EALREADY == 114 && EINPROGRESS == 115, "SafeSharp.Library.SocketErrors");
            _Static_assert(POLLOUT == {{LlvmRuntime.PollOutput}}, "POLLOUT");
            _Static_assert(CLOCK_MONOTONIC == {{LlvmRuntime.SteadyClock}}, "CLOCK_MONOTONIC");
            _Static_assert(sizeof(struct timespec) == 16 && offsetof(struct timespec, tv_nsec) == 8, "struct timespec is { i64, i64 }");
            _Static_assert(SIGPIPE == {{LlvmRuntime.BrokenPipeSignal}}, "SIGPIPE");
            _Static_assert(EPIPE == {{LlvmRuntime.BrokenPipe}}, "EPIPE");
            _Static_assert(sizeof(struct pollfd) == 8 && offsetof(struct pollfd, fd) == 0 && offsetof(struct pollfd, events) == 4
                && offsetof(struct pollfd, revents) == 6, "struct pollfd is { i32, i16, i16 }");
            _Static_assert(sizeof(((struct pollfd *)0)->fd) == 4 && sizeof(((struct pollfd *)0)->events) == 2
                && sizeof(((struct pollfd *)0)->revents) == 2 && sizeof(nfds_t) == 8, "the parts of poll");
            _Static_assert(sizeof(int) == 4 && sizeof(long) == 8 && sizeof(void *) == 8 && sizeof(size_t) == 8
                && sizeof(ssize_t) == 8, "the sizes of the types");
            _Static_assert(sizeof(pthread_attr_t) <= 64 && _Alignof(pthread_attr_t) <= 16, "pthread_attr_t fits into [4 x i128]");
            _Static_assert(sizeof(pthread_t) == 8, "pthread_t is an i64");
            _Static_assert(sizeof(pthread_mutex_t) == 40 && _Alignof(pthread_mutex_t) == 8 && sizeof(pthread_cond_t) == 48 && _Alignof(pthread_cond_t) == 8 && sizeof(pthread_t) == 8 && _Alignof(pthread_t) == 8, "{{LlvmRuntime.LinuxLock}}");
            _Static_assert(PTHREAD_STACK_MIN <= {{LlvmRuntime.WorkerStack}}, "the stack of the other threads is large enough");
            static const pthread_mutex_t mutex = PTHREAD_MUTEX_INITIALIZER;
            static const pthread_cond_t condition = PTHREAD_COND_INITIALIZER;
            _Static_assert(M_ARENA_MAX == {{LlvmRuntime.ArenaLimit}}, "the option of mallopt that limits the arenas");
            _Static_assert(PTHREAD_STACK_MIN <= {{LlvmRuntime.ThreadStack}}, "the stack of the thread is large enough");

            int main(void)
            {
                (void)c_calloc; (void)c_free; (void)c_exit; (void)c_write; (void)c_read; (void)c_signal; (void)c_errno_location; (void)c_poll;
                (void)c_mallopt; (void)c_getrandom; (void)c_attr_init; (void)c_attr_setstacksize; (void)c_attr_setguardsize; (void)c_create; (void)c_join;
                (void)c_open; (void)c_close; (void)c_send; (void)c_flock; (void)c_ftruncate; (void)c_clock_gettime;
                (void)c_socket; (void)c_setsockopt; (void)c_bind; (void)c_listen; (void)c_getsockname; (void)c_connect; (void)c_shutdown;
                (void)c_pause; (void)c_mutex_lock; (void)c_mutex_unlock; (void)c_cond_wait; (void)c_cond_broadcast; (void)c_self;

                // A new object is all zero, and that is a lock that nobody has.
                static const char zero[sizeof(pthread_cond_t)];
                if (memcmp(&mutex, zero, sizeof(mutex)) != 0 || memcmp(&condition, zero, sizeof(condition)) != 0) return 2;
                return c_accept4() == 0 && c_getaffinity() == 0 && SIG_IGN == (void (*)(int)){{LlvmRuntime.IgnoreSignal}} ? 0 : 1;
            }

            """);

        // Only declared for programs that ask for GNU extensions, which change the other headers.
        string accept = directory.Write("accept.c", $$"""
            #define _GNU_SOURCE
            #include <fcntl.h>
            #include <sched.h>
            #include <sys/socket.h>
            #include <time.h>

            _Static_assert((O_PATH | O_CLOEXEC) == {{LlvmRuntime.OpenNothing}}, "O_PATH | O_CLOEXEC");
            _Static_assert(sizeof(__SOCKADDR_ARG) == sizeof(void *), "one pointer of several types");
            int check_accept4(void);

            int check_accept4(void)
            {
                int (*const c_accept4)(int, __SOCKADDR_ARG, unsigned int *restrict, int) = accept4;
                return c_accept4 == 0;
            }

            _Static_assert(CLOCK_MONOTONIC_COARSE == {{LlvmRuntime.CoarseClock}}, "CLOCK_MONOTONIC_COARSE");
            _Static_assert(sizeof(cpu_set_t) <= 1024, "a cpu_set_t fits into 1,024 bytes");
            int check_getaffinity(void);

            int check_getaffinity(void)
            {
                int (*const c_getaffinity)(int, unsigned long, cpu_set_t *) = sched_getaffinity;
                return c_getaffinity == 0;
            }

            """);
        string program = Gcc(directory, ["-std=gnu11", "-Wall", "-Wextra", "-Werror", "-o", directory.PathOf("abi"), code, accept]);

        Assert.Equal((0, "", ""), RunNative(program));
    }

    /// <summary>Runs a program through <see cref="NativeProgram.Execute(string, string)"/>: a signal N ends it with -N.</summary>
    private static (int, string, string) RunNative(string program)
    {
        var run = NativeProgram.Execute(program);
        return (run.ExitCode, run.StandardOutput, run.StandardError);
    }

    /// <summary>
    /// Starts a program through the launcher with a report, closes its output, and returns its status, the report's ending,
    /// whether it ignored SIGPIPE, and its standard error.
    /// </summary>
    private static (int, string, bool, string) WriteIntoClosedPipe(TempDirectory directory, string launcher, params string[] program)
    {
        var report = new Report(directory);
        using var process = Start(launcher, [.. report.Options, "--default-sigpipe", .. program]);
        Assert.NotNull(process.StandardOutput.ReadLine()); // It has started and writes.
        bool ignored = (Status(report.Pid, "SigIgn") & BrokenPipeBit) != 0;
        process.StandardOutput.Close();
        string error = process.StandardError.ReadToEnd();
        int status = process.Finish();
        return (status, report.Ending, ignored, error);
    }

    /// <summary>A started program that is killed if it runs longer than the time limit, so that a hang fails the test.</summary>
    private sealed class Watched : IDisposable
    {
        private readonly Process _process;
        private readonly Timer _watchdog;
        private volatile bool _expired;

        public Watched(Process process)
        {
            _process = process;
            _watchdog = new Timer(_ => Expire(), null, NativeProgram.TimeLimit, Timeout.InfiniteTimeSpan);
        }

        public StreamWriter StandardInput => _process.StandardInput;

        public StreamReader StandardOutput => _process.StandardOutput;

        public StreamReader StandardError => _process.StandardError;

        public int Id => _process.Id;

        public int Finish()
        {
            if (!_process.WaitForExit(NativeProgram.TimeLimit))
            {
                Expire();
            }

            _process.WaitForExit();
            Assert.False(_expired, $"{_process.StartInfo.FileName} did not finish within {NativeProgram.TimeLimit.TotalSeconds:0} seconds");
            return _process.ExitCode;
        }

        public void Dispose()
        {
            _watchdog.Dispose();
            if (!_process.HasExited)
            {
                Expire();
            }

            _process.Dispose();
        }

        private void Expire()
        {
            _expired = true;
            try
            {
                _process.Kill(entireProcessTree: true); // With --report, the program is a child of the launcher.
            }
            catch (InvalidOperationException)
            {
                // It has ended.
            }
        }
    }

    /// <summary>Whether \r is the whole end of the line can only be known when the next byte comes, see ADR-0033.</summary>
    [Theory]
    [InlineData("\nb", "a|b")]
    [InlineData("b", "a|b")]
    [InlineData("", "a|none")]
    public async Task A_line_waits_for_the_byte_after_a_carriage_return(string rest, string output)
    {
        HostTarget.RequireLinux("the test watches the program through its pipes");
        using var directory = new TempDirectory();
        const string Source = "using System; static class Program { static string Next() => Console.ReadLine() ?? \"none\"; static void Main() { string first = Next(); Console.Write(first + \"|\"); Console.Write(Next()); } }";
        using var program = StartWithOpenInput(SafeSharpCli.Build(directory.Write("p.cs", Source), directory.PathOf("p"), 3));

        program.StandardInput.Write("a\r");
        program.StandardInput.Flush();
        var next = program.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        Assert.NotSame(next, await Task.WhenAny(next, Task.Delay(300, TestContext.Current.CancellationToken)));
        program.StandardInput.Write(rest);
        program.StandardInput.Close();

        Assert.Equal(output, await next);
        Assert.Equal(0, program.Finish());
    }

    private static Watched Start(string program, params string[] arguments) => Start(program, arguments, closeInput: true);

    /// <summary>Starts a program whose standard input is a pipe that stays open and empty until it is disposed.</summary>
    private static Watched StartWithOpenInput(string program, params string[] arguments) => Start(program, arguments, closeInput: false);

    private static Watched Start(string program, string[] arguments, bool closeInput)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        var process = Process.Start(start)!;
        if (closeInput)
        {
            process.StandardInput.Close();
        }

        return new Watched(process);
    }

    /// <summary>A hexadecimal field of /proc/[pid]/status.</summary>
    private static ulong Status(int pid, string field) => ulong.Parse(
        File.ReadAllLines($"/proc/{pid}/status").Single(l => l.StartsWith(field + ":", StringComparison.Ordinal))[(field.Length + 1)..].Trim(),
        NumberStyles.HexNumber,
        CultureInfo.InvariantCulture);

    /// <summary>
    /// The file of the launcher's <c>--report</c> (<see cref="ProgramLauncher"/>), for programs that the tests start and
    /// watch themselves: the program's pid, written before it starts, and, once it has ended, <c>exited N</c> or
    /// <c>signaled N</c>. <see cref="Process.ExitCode"/> reports both <c>_exit(134)</c> and SIGABRT as 134, and any signal
    /// as 128 plus its number; the wait status tells them apart.
    /// </summary>
    private sealed class Report(TempDirectory directory)
    {
        private readonly string _path = directory.PathOf($"report-{Guid.NewGuid():N}.txt");

        public string[] Options => ["--report", _path];

        public int Pid => Lines() is [string first, ..] && first.StartsWith("pid ", StringComparison.Ordinal)
            ? int.Parse(first["pid ".Length..], CultureInfo.InvariantCulture)
            : throw new Xunit.Sdk.XunitException($"the launcher reported no pid: {string.Join('|', Lines())}");

        public string Ending => Lines() is [_, string ending] ? ending : $"incomplete report: {string.Join('|', Lines())}";

        private string[] Lines() => File.Exists(_path) ? File.ReadAllLines(_path) : [];
    }

    /// <summary>The same program on .NET, if asked, and natively at O0 and O3, as command lines.</summary>
    private static IEnumerable<string[]> Programs(TempDirectory directory, string source, bool managed)
    {
        if (managed)
        {
            string assembly = directory.PathOf("managed.dll");
            var compiled = ManagedOracle.Compile(directory.Write("managed.cs", source), assembly);
            Assert.True(compiled.Succeeded, compiled.AllOutput);
            yield return [ManagedOracle.DotNet, "exec", assembly];
        }

        yield return [Native(directory, source, 0)];
        yield return [Native(directory, source, 3)];
    }

    private static string Native(TempDirectory directory, string source, int level) =>
        SafeSharpCli.Build(directory.Write($"native{level}.cs", source), directory.PathOf($"native{level}"), level);

    /// <summary>The pipeline of NativeBackend, with a fake of functions of glibc linked into the executable.</summary>
    private static string LinkedWithFake(TempDirectory directory, string source, int level, string fakeCode)
    {
        string module = directory.PathOf("p.ll");
        var emitted = SafeSharpCli.RunInProcess("emit-llvm", directory.Write("p.cs", source), "-o", module);
        Assert.True(emitted.Succeeded, emitted.AllOutput);
        var toolchain = NativeToolchain.Locate();
        if (level == 3)
        {
            Tool(directory, toolchain.Opt, "-passes=default<O3>", "-S", module, "-o", module);
        }

        Tool(directory, toolchain.Llc, $"-O{level}", "-filetype=obj", "-relocation-model=pic", module, "-o", directory.PathOf("p.o"));
        string fake = directory.Write("fake.c", fakeCode);
        return Gcc(directory, ["-pie", "-Wall", "-Werror", "-o", directory.PathOf("p"), directory.PathOf("p.o"), fake]);
    }

    /// <summary>
    /// The executable's own definitions replace those of glibc for the program's calls. Real writes and reads go to the
    /// system directly, so that they do not come back here.
    /// </summary>
    private const string FakeSystem = """
        #define _GNU_SOURCE
        #include <errno.h>
        #include <fcntl.h>
        #include <poll.h>
        #include <stdarg.h>
        #include <stdio.h>
        #include <stdlib.h>
        #include <string.h>
        #include <sys/syscall.h>
        #include <unistd.h>

        /* The fake itself failed; 99 is no status of a SafeSharp program. */
        static void broken(void) { _exit(99); }

        static int error_number;
        static int writes, reads, polls, randoms;

        int *__errno_location(void) { return &error_number; }

        /* The action of the call with this index, or NULL after the end of the script. */
        static const char *action(const char *variable, int index, char *buffer, size_t size)
        {
            const char *script = getenv(variable);
            for (int i = 0; script != NULL && i < index; i++)
            {
                script = strchr(script, ',');
                if (script != NULL) script++;
            }

            if (script == NULL || *script == 0) return NULL;
            size_t length = strcspn(script, ",");
            if (length >= size) broken();
            memcpy(buffer, script, length);
            buffer[length] = 0;
            return buffer;
        }

        static void record(const char *format, ...)
        {
            char line[256];
            va_list arguments;
            va_start(arguments, format);
            int length = vsnprintf(line, sizeof line, format, arguments);
            va_end(arguments);
            int log = open(getenv("FAKE_LOG"), O_WRONLY | O_APPEND | O_CREAT, 0644);
            if (log < 0 || length < 0 || syscall(SYS_write, log, line, (size_t)length) != length) broken();
            close(log);
        }

        /* Fails like the system, with an errno, if the action names one. */
        static int failure(const char *name)
        {
            static const struct { const char *name; int code; } codes[] =
                { { "eintr", EINTR }, { "eagain", EAGAIN }, { "eio", EIO }, { "epipe", EPIPE }, { "einval", EINVAL } };
            for (size_t i = 0; i < sizeof codes / sizeof codes[0]; i++)
            {
                if (strcmp(name, codes[i].name) == 0) return codes[i].code;
            }

            return 0;
        }

        static void finish(const char *call, int descriptor, unsigned long count, long result, const char *name)
        {
            if (result < 0) record("%s %d %lu -> %ld %s\n", call, descriptor, count, result, name);
            else record("%s %d %lu -> %ld\n", call, descriptor, count, result);
        }

        ssize_t write(int descriptor, const void *bytes, size_t count)
        {
            char buffer[32];
            const char *name = action("FAKE_WRITES", writes++, buffer, sizeof buffer);
            long result;
            if (name == NULL) result = syscall(SYS_write, descriptor, bytes, count);
            else if (failure(name) != 0) { error_number = failure(name); result = -1; }
            else if (strcmp(name, "zero") == 0) result = 0;
            else
            {
                size_t part = strtoul(name, NULL, 10);
                result = syscall(SYS_write, descriptor, bytes, part < count ? part : count);
            }

            finish("write", descriptor, count, result, name);
            return result;
        }

        ssize_t read(int descriptor, void *bytes, size_t count)
        {
            char buffer[32];
            const char *name = action("FAKE_READS", reads++, buffer, sizeof buffer);
            long result;
            if (name == NULL) result = syscall(SYS_read, descriptor, bytes, count);
            else if (failure(name) != 0) { error_number = failure(name); result = -1; }
            else if (strcmp(name, "zero") == 0) result = 0;
            else broken();
            finish("read", descriptor, count, result, name);
            return result;
        }

        /* "same" gives zeros, which the runtime must not take for a missing seed. */
        ssize_t getrandom(void *bytes, size_t count, unsigned int flags)
        {
            char buffer[32];
            const char *name = action("FAKE_RANDOMS", randoms++, buffer, sizeof buffer);
            long result = count;
            memset(bytes, name != NULL && strcmp(name, "same") == 0 ? 0 : 0x5A, count);
            if (name != NULL && failure(name) != 0) { error_number = failure(name); result = -1; }
            finish("getrandom", flags, count, result, name);
            return result;
        }

        int poll(struct pollfd *requests, nfds_t count, int timeout)
        {
            char buffer[32];
            const char *name = action("FAKE_POLLS", polls++, buffer, sizeof buffer);
            int result;
            if (name == NULL || strcmp(name, "ready") == 0) { requests[0].revents = POLLOUT; result = 1; }
            else if (failure(name) != 0) { error_number = failure(name); result = -1; }
            else broken();
            if (result < 0) record("poll %d %d %lu %d -> %d %s\n", requests[0].fd, requests[0].events, (unsigned long)count, timeout, result, name);
            else record("poll %d %d %lu %d -> %d\n", requests[0].fd, requests[0].events, (unsigned long)count, timeout, result);
            return result;
        }

        """;

    /// <summary>
    /// Fakes of the functions that start the thread, and of mallopt, which limits the heap before. Each does what glibc
    /// does, through the next definition of its name, unless FAKE_FAIL names it; then it returns an error, as glibc would:
    /// mallopt returns 0. A failing join waits for the thread first.
    /// </summary>
    private const string FakeThreads = """
        #define _GNU_SOURCE
        #include <dlfcn.h>
        #include <errno.h>
        #include <fcntl.h>
        #include <pthread.h>
        #include <stdarg.h>
        #include <stdio.h>
        #include <stdlib.h>
        #include <string.h>
        #include <sys/syscall.h>
        #include <unistd.h>

        /// The fake itself failed; 99 is no status of a SafeSharp program.
        static void broken(void) { _exit(99); }

        static void record(const char *format, ...)
        {
            char line[256];
            va_list arguments;
            va_start(arguments, format);
            int length = vsnprintf(line, sizeof line, format, arguments);
            va_end(arguments);
            int log = open(getenv("FAKE_LOG"), O_WRONLY | O_APPEND | O_CREAT, 0644);
            if (log < 0 || length < 0 || syscall(SYS_write, log, line, (size_t)length) != length) broken();
            close(log);
        }

        static int fails(const char *call)
        {
            const char *failing = getenv("FAKE_FAIL");
            return failing != NULL && strcmp(failing, call) == 0;
        }

        static void *next(const char *name)
        {
            void *function = dlsym(RTLD_NEXT, name);
            if (function == NULL) broken();
            return function;
        }

        int mallopt(int option, int value)
        {
            int (*real)(int, int) = next("mallopt");
            int result = fails("mallopt") ? 0 : real(option, value);
            record("mallopt %d %d -> %d\n", option, value, result);
            return result;
        }

        int pthread_attr_init(pthread_attr_t *attributes)
        {
            int (*real)(pthread_attr_t *) = next("pthread_attr_init");
            int result = fails("init") ? EINVAL : real(attributes);
            record("init -> %d\n", result);
            return result;
        }

        int pthread_attr_setstacksize(pthread_attr_t *attributes, size_t size)
        {
            int (*real)(pthread_attr_t *, size_t) = next("pthread_attr_setstacksize");
            int result = fails("stack size") ? EINVAL : real(attributes, size);
            record("stack size %zu -> %d\n", size, result);
            return result;
        }

        int pthread_attr_setguardsize(pthread_attr_t *attributes, size_t size)
        {
            int (*real)(pthread_attr_t *, size_t) = next("pthread_attr_setguardsize");
            int result = fails("guard size") ? EINVAL : real(attributes, size);
            record("guard size %zu -> %d\n", size, result);
            return result;
        }

        int pthread_create(pthread_t *thread, const pthread_attr_t *attributes, void *(*start)(void *), void *argument)
        {
            int (*real)(pthread_t *, const pthread_attr_t *, void *(*)(void *), void *) = next("pthread_create");
            size_t stack = 0, guard = 0;
            if (pthread_attr_getstacksize(attributes, &stack) != 0 || pthread_attr_getguardsize(attributes, &guard) != 0) broken();
            int result = fails("create") ? EAGAIN : real(thread, attributes, start, argument);
            record("create with stack %zu and guard %zu -> %d\n", stack, guard, result);
            return result;
        }

        int pthread_join(pthread_t thread, void **value)
        {
            int (*real)(pthread_t, void **) = next("pthread_join");
            int result = real(thread, value);
            if (result == 0 && fails("join")) result = EINVAL;
            record("join -> %d\n", result);
            return result;
        }

        """;

    internal static void Tool(TempDirectory directory, string tool, params string[] arguments)
    {
        var result = ProcessRunner.Run(tool, arguments, TimeSpan.FromMinutes(1), directory.Root, e => NativeBackend.LinuxEnvironment(e, directory.Root));
        Assert.True(result.Succeeded, result.AllOutput);
    }

    /// <summary>Compiles and links C with the linker of the toolchain, in its environment, and returns the output.</summary>
    internal static string Gcc(TempDirectory directory, string[] arguments)
    {
        var result = ProcessRunner.Run(
            "/usr/bin/gcc", arguments, TimeSpan.FromMinutes(1), directory.Root, e => NativeBackend.LinuxEnvironment(e, directory.Root));
        Assert.True(result.Succeeded, result.AllOutput);
        return arguments[Array.IndexOf(arguments, "-o") + 1];
    }
}
