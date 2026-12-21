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
        string launcher = Launcher(directory);

        // The control: at its default, SIGPIPE ends a program that goes on writing, with 128 + 13.
        Assert.Equal((141, false, ""), WriteIntoClosedPipe(launcher, "/usr/bin/yes"));

        foreach (string[] program in Programs(directory, ManyLines, managed: true))
        {
            Assert.Equal((3, true, ""), WriteIntoClosedPipe(launcher, program));
        }
    }

    /// <summary>A failure still ends with its status if its message cannot be written.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_failure_ends_with_its_status_when_the_standard_error_is_a_closed_pipe(int level)
    {
        HostTarget.RequireLinux("Windows has no SIGPIPE");
        using var directory = new TempDirectory();
        string executable = Native(directory, ManyLinesThenFailure, level);

        using var process = Start(Launcher(directory), "--default-sigpipe", executable);
        process.StandardError.Close();
        Assert.Equal("0123456789", process.StandardOutput.ReadLine());
        bool ignored = (Status(process, "SigIgn") & BrokenPipeBit) != 0;
        string rest = process.StandardOutput.ReadToEnd();

        Assert.Equal((LlvmEmitter.FailureStatus, true, 99_999 * 11), (process.Finish(), ignored, rest.Length));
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
        string launcher = Launcher(directory);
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

    public static TheoryData<string, string, string, string, string, string, string, int> Scenarios => new()
    {
        // Program, results of write, of poll, of read, the calls, what reaches the standard output and error, status.
        // Errors other than EINTR end a write, or count as the end of the input, as ADR-0011 says; a read after that reads
        // again. .NET on Linux throws instead, except for EPIPE. ADR-0015 records this as a question for the owner.
        { Writer, "3,eintr,4", "", "", "write 1 10 -> 3|write 1 7 -> -1 eintr|write 1 7 -> 4|write 1 3 -> 3", "abcdefghij", "", 7 },
        { Writer, "eagain", "eintr,ready", "", "write 1 10 -> -1 eagain|poll 1 4 1 -1 -> -1 eintr|poll 1 4 1 -1 -> 1|write 1 10 -> 10", "abcdefghij", "", 7 },
        { Writer, "eagain,eagain", "", "", "write 1 10 -> -1 eagain|poll 1 4 1 -1 -> 1|write 1 10 -> -1 eagain|poll 1 4 1 -1 -> 1|write 1 10 -> 10", "abcdefghij", "", 7 },
        { Writer, "eagain", "einval", "", "write 1 10 -> -1 eagain|poll 1 4 1 -1 -> -1 einval", "", "", 7 },
        { Writer, "2,eio", "", "", "write 1 10 -> 2|write 1 8 -> -1 eio", "ab", "", 7 },
        { Writer, "2,zero", "", "", "write 1 10 -> 2|write 1 8 -> 0", "ab", "", 7 },
        { Writer, "epipe", "", "", "write 1 10 -> -1 epipe", "", "", 7 },
        { Failure, "5", "", "", "write 2 28 -> 5|write 2 23 -> 23", "", "safesharp: division by zero\n", 134 },
        { Failure, "eio", "", "", "write 2 28 -> -1 eio", "", "", 134 },
        { Reader, "", "", "eintr", "read 0 4096 -> -1 eintr|read 0 4096 -> 2|write 1 3 -> 3|write 1 1 -> 1|write 1 3 -> 3", "120 121", "", 0 },
        { Reader, "", "", "eagain", "read 0 4096 -> -1 eagain|read 0 4096 -> 2|write 1 1 -> 1|write 1 1 -> 1|write 1 1 -> 1|write 1 3 -> 3", "-1 120", "", 0 },
        { Reader, "", "", "eio,eio", "read 0 4096 -> -1 eio|read 0 4096 -> -1 eio|write 1 1 -> 1|write 1 1 -> 1|write 1 1 -> 1|write 1 1 -> 1|write 1 1 -> 1", "-1 -1", "", 0 },
    };

    private const string Writer = "static class Program { static int Main() { System.Console.Write(\"abcdefghij\"); return 7; } }";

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
            string executable = LinkedWithFakeSystem(directory, source, level);
            string log = directory.PathOf("calls.log");

            var run = ProcessRunner.Run(executable, [], NativeProgram.TimeLimit, directory.Root, environment =>
            {
                environment["FAKE_WRITES"] = writes;
                environment["FAKE_POLLS"] = polls;
                environment["FAKE_READS"] = reads;
                environment["FAKE_LOG"] = log;
            }, input: "xy"u8.ToArray());

            string[] recorded = File.Exists(log) ? File.ReadAllLines(log) : [];
            Assert.Equal((status, output, error, false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
            Assert.Equal(calls.Split('|'), recorded);
        }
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
            ["declare ptr @signal(i32, ptr)"] = "void (*(*const c_signal)(int, void (*)(int)))(int) = signal;",
            ["declare ptr @__errno_location()"] = "int *(*const c_errno_location)(void) = __errno_location;",
            ["declare i32 @poll(ptr, i64, i32)"] = "int (*const c_poll)(struct pollfd *, unsigned long, int) = poll;",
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
            #include <poll.h>
            #include <signal.h>
            #include <stddef.h>
            #include <stdlib.h>
            #include <unistd.h>

            {{string.Join("\n", functions.Values.Select(f => "static " + f))}}

            _Static_assert(EINTR == {{LlvmRuntime.Interrupted}}, "EINTR");
            _Static_assert(EAGAIN == {{LlvmRuntime.TryAgain}} && EWOULDBLOCK == EAGAIN, "EAGAIN");
            _Static_assert(POLLOUT == {{LlvmRuntime.PollOutput}}, "POLLOUT");
            _Static_assert(SIGPIPE == {{LlvmRuntime.BrokenPipeSignal}}, "SIGPIPE");
            _Static_assert(sizeof(struct pollfd) == 8 && offsetof(struct pollfd, fd) == 0 && offsetof(struct pollfd, events) == 4
                && offsetof(struct pollfd, revents) == 6, "struct pollfd is { i32, i16, i16 }");
            _Static_assert(sizeof(((struct pollfd *)0)->fd) == 4 && sizeof(((struct pollfd *)0)->events) == 2
                && sizeof(((struct pollfd *)0)->revents) == 2 && sizeof(nfds_t) == 8, "the parts of poll");
            _Static_assert(sizeof(int) == 4 && sizeof(long) == 8 && sizeof(void *) == 8 && sizeof(size_t) == 8
                && sizeof(ssize_t) == 8, "the sizes of the types");

            int main(void)
            {
                (void)c_calloc; (void)c_free; (void)c_exit; (void)c_write; (void)c_read; (void)c_signal; (void)c_errno_location; (void)c_poll;
                return SIG_IGN == (void (*)(int)){{LlvmRuntime.IgnoreSignal}} ? 0 : 1;
            }

            """);
        string program = Gcc(directory, ["-std=gnu11", "-Wall", "-Wextra", "-Werror", "-o", directory.PathOf("abi"), code]);

        Assert.Equal((0, "", ""), RunOk(program));
    }

    private static (int, string, string) RunOk(string program)
    {
        var run = NativeProgram.Execute(program);
        return (run.ExitCode, run.StandardOutput, run.StandardError);
    }

    /// <summary>Starts a program and returns its status, whether it ignored SIGPIPE, and its standard error.</summary>
    private static (int, bool, string) WriteIntoClosedPipe(string launcher, params string[] program)
    {
        using var process = Start(launcher, ["--default-sigpipe", .. program]);
        Assert.NotNull(process.StandardOutput.ReadLine()); // It has started and writes.
        bool ignored = (Status(process, "SigIgn") & BrokenPipeBit) != 0;
        process.StandardOutput.Close();
        string error = process.StandardError.ReadToEnd();
        return (process.Finish(), ignored, error);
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
                _process.Kill();
            }
            catch (InvalidOperationException)
            {
                // It has ended.
            }
        }
    }

    private static Watched Start(string program, params string[] arguments)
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
        process.StandardInput.Close();
        return new Watched(process);
    }

    /// <summary>A hexadecimal field of /proc/[pid]/status.</summary>
    private static ulong Status(Watched process, string field) => ulong.Parse(
        File.ReadAllLines($"/proc/{process.Id}/status").Single(l => l.StartsWith(field + ":", StringComparison.Ordinal))[(field.Length + 1)..].Trim(),
        NumberStyles.HexNumber,
        CultureInfo.InvariantCulture);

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

    /// <summary>
    /// <c>launcher [--default-sigpipe] [--nonblocking-output] program [arguments]</c> starts the program with SIGPIPE at
    /// its default, or with a non-blocking standard output. A shell cannot do the first: POSIX does not let it reset a
    /// signal that was ignored when it started.
    /// </summary>
    private static string Launcher(TempDirectory directory)
    {
        string code = directory.Write("launcher.c", """
            #include <fcntl.h>
            #include <signal.h>
            #include <string.h>
            #include <unistd.h>

            int main(int argc, char **argv)
            {
                int i = 1;
                for (; i < argc && strncmp(argv[i], "--", 2) == 0; i++)
                {
                    if (strcmp(argv[i], "--default-sigpipe") == 0)
                    {
                        if (signal(SIGPIPE, SIG_DFL) == SIG_ERR) return 125;
                    }
                    else if (strcmp(argv[i], "--nonblocking-output") == 0)
                    {
                        int flags = fcntl(1, F_GETFL);
                        if (flags < 0 || fcntl(1, F_SETFL, flags | O_NONBLOCK) < 0) return 125;
                    }
                    else return 125;
                }

                if (i == argc) return 125;
                execv(argv[i], argv + i);
                return 126;
            }

            """);
        return Gcc(directory, ["-Wall", "-Werror", "-o", directory.PathOf("launcher"), code]);
    }

    /// <summary>The pipeline of NativeBackend, with the fake system of fake.c linked into the executable.</summary>
    private static string LinkedWithFakeSystem(TempDirectory directory, string source, int level)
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
        string fake = directory.Write("fake.c", FakeSystem);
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

        static int error_number;
        static int writes, reads, polls;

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
            if (length >= size) abort();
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
            if (log < 0 || length < 0 || syscall(SYS_write, log, line, (size_t)length) != length) abort();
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
            else abort();
            finish("read", descriptor, count, result, name);
            return result;
        }

        int poll(struct pollfd *requests, nfds_t count, int timeout)
        {
            char buffer[32];
            const char *name = action("FAKE_POLLS", polls++, buffer, sizeof buffer);
            int result;
            if (name == NULL || strcmp(name, "ready") == 0) { requests[0].revents = POLLOUT; result = 1; }
            else if (failure(name) != 0) { error_number = failure(name); result = -1; }
            else abort();
            if (result < 0) record("poll %d %d %lu %d -> %d %s\n", requests[0].fd, requests[0].events, (unsigned long)count, timeout, result, name);
            else record("poll %d %d %lu %d -> %d\n", requests[0].fd, requests[0].events, (unsigned long)count, timeout, result);
            return result;
        }

        """;

    private static void Tool(TempDirectory directory, string tool, params string[] arguments)
    {
        var result = ProcessRunner.Run(tool, arguments, TimeSpan.FromMinutes(1), directory.Root, e => NativeBackend.LinuxEnvironment(e, directory.Root));
        Assert.True(result.Succeeded, result.AllOutput);
    }

    /// <summary>Compiles and links C with the linker of the toolchain, in its environment, and returns the output.</summary>
    private static string Gcc(TempDirectory directory, string[] arguments)
    {
        var result = ProcessRunner.Run(
            "/usr/bin/gcc", arguments, TimeSpan.FromMinutes(1), directory.Root, e => NativeBackend.LinuxEnvironment(e, directory.Root));
        Assert.True(result.Succeeded, result.AllOutput);
        return arguments[Array.IndexOf(arguments, "-o") + 1];
    }
}
