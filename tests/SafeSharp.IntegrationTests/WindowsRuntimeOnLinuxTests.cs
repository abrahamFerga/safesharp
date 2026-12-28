using System.Collections.Concurrent;
using SafeSharp.Backend.LLVM;
using SafeSharp.Frontend.Roslyn;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// The runtime of Windows (ADR-0019), run on Linux: the Windows module of a program, given the triple and data layout of
/// Linux, linked with a fake of the C runtime and kernel32 that returns what the scenario says and records every call.
/// This checks the logic of the runtime against results that the measurements on Windows reported and that a real system
/// does not return on demand. It checks neither the calling convention nor the real C runtime and Windows:
/// <see cref="WindowsRuntimeTests"/> does that, on Windows.
/// </summary>
public class WindowsRuntimeOnLinuxTests
{
    public static TheoryData<string, string, string, string, string, string, string, int> Scenarios => new()
    {
        // Program, the standard handles and the probe, results of _write, results of _read, the calls, what reaches the
        // standard output and error, status. The fake records GetStdHandle, WriteFile, _write, _read and _get_doserrno.
        // Standard output is decided once, at the first write, as .NET creates Console.Out: no handle, or a WriteFile of
        // zero bytes that fails, drops all output. Standard input without a handle is the end of the input.
        { Writer, "", "", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 10 -> 10", "abcdefghij", "", 7 },
        { TwoWrites, "", "", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 3 -> 3|_write 1 4 -> 4", "abcdefg", "", 7 },
        { TwoWrites, "output=0", "", "", "GetStdHandle -11 -> 0", "", "", 7 },
        { TwoWrites, "output=-1", "", "", "GetStdHandle -11 -> -1", "", "", 7 },
        { TwoWrites, "probe=fails", "", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 0", "", "", 7 },
        { WriteNothing, "", "", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1", "", "", 7 },
        // ADR-0045: standard error has its own handle, and the message of a failure does not ask for one.
        { ErrorAndFailure, "", "", "", "GetStdHandle -12 -> 12|WriteFile 12 0 -> 1|_write 2 4 -> 4|" + ReaderOutput + "|_write 1 1 -> 1|_write 2 3 -> 3|_write 2 36 -> 36", "o", "e1\r\ne\r\nsafesharp: p.cs:1: division by zero\n", 134 },
        { ErrorAndFailure, "error=0", "", "", "GetStdHandle -12 -> 0|" + ReaderOutput + "|_write 1 1 -> 1|_write 2 36 -> 36", "o", "safesharp: p.cs:1: division by zero\n", 134 },
        { ErrorAndFailure, "output=0", "", "", "GetStdHandle -12 -> 12|WriteFile 12 0 -> 1|_write 2 4 -> 4|GetStdHandle -11 -> 0|_write 2 3 -> 3|_write 2 36 -> 36", "", "e1\r\ne\r\nsafesharp: p.cs:1: division by zero\n", 134 },
        { Failure, "", "", "", "_write 2 36 -> 36", "", "safesharp: p.cs:1: division by zero\n", 134 },

        // A closed pipe is ignored, as .NET ignores it, and the next write is tried again. Every other error, and a write of
        // fewer bytes than asked, ends the program; an error while writing the message is ignored.
        { TwoWrites, "", "e232", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 3 -> -1|_get_doserrno -> 232|_write 1 4 -> 4", "defg", "", 7 },
        { TwoWrites, "", "e109", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 3 -> -1|_get_doserrno -> 109|_write 1 4 -> 4", "defg", "", 7 },
        { TwoWrites, "", "e233", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 3 -> -1|_get_doserrno -> 233|_write 1 4 -> 4", "defg", "", 7 },
        { Writer, "", "e5", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 10 -> -1|_get_doserrno -> 5|_write 2 35 -> 35", "", CannotWrite, 134 },
        { Writer, "", "e112", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 10 -> -1|_get_doserrno -> 112|_write 2 35 -> 35", "", CannotWrite, 134 },
        { Writer, "", "e0", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 10 -> -1|_get_doserrno -> 0|_write 2 35 -> 35", "", CannotWrite, 134 },
        { Writer, "", "3", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 10 -> 3|_write 2 35 -> 35", "abc", CannotWrite, 134 },
        { Writer, "", "zero", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 10 -> 0|_write 2 35 -> 35", "", CannotWrite, 134 },
        { Writer, "", "twice", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 10 -> 20", "abcdefghij", "", 7 },
        { Writer, "", "e5,e5", "", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 10 -> -1|_get_doserrno -> 5|_write 2 35 -> -1", "", "", 134 },

        // The input is "xy". A closed pipe is the end of the input, and the next read reads again, as on .NET. Every other
        // error ends the program, also ERROR_PIPE_NOT_CONNECTED, which .NET ignores only when writing.
        { Reader, "", "", "", "GetStdHandle -10 -> 10|_read 0 4096 -> 2|" + ReaderOutput + "|_write 1 3 -> 3|_write 1 1 -> 1|_write 1 3 -> 3", "120 121", "", 0 },
        { Reader, "input=0", "", "", "GetStdHandle -10 -> 0|" + ReaderOutput + "|_write 1 2 -> 2|_write 1 1 -> 1|_write 1 2 -> 2", "-1 -1", "", 0 },
        { Reader, "input=-1", "", "", "GetStdHandle -10 -> -1|" + ReaderOutput + "|_write 1 2 -> 2|_write 1 1 -> 1|_write 1 2 -> 2", "-1 -1", "", 0 },
        { Reader, "", "", "zero,zero", "GetStdHandle -10 -> 10|_read 0 4096 -> 0|_read 0 4096 -> 0|" + ReaderOutput + "|_write 1 2 -> 2|_write 1 1 -> 1|_write 1 2 -> 2", "-1 -1", "", 0 },
        { Reader, "", "", "e232", "GetStdHandle -10 -> 10|_read 0 4096 -> -1|_get_doserrno -> 232|_read 0 4096 -> 2|" + ReaderOutput + "|_write 1 2 -> 2|_write 1 1 -> 1|_write 1 3 -> 3", "-1 120", "", 0 },
        { Reader, "", "", "e109", "GetStdHandle -10 -> 10|_read 0 4096 -> -1|_get_doserrno -> 109|_read 0 4096 -> 2|" + ReaderOutput + "|_write 1 2 -> 2|_write 1 1 -> 1|_write 1 3 -> 3", "-1 120", "", 0 },
        { Reader, "", "", "e233", "GetStdHandle -10 -> 10|_read 0 4096 -> -1|_get_doserrno -> 233|_write 2 33 -> 33", "", CannotRead, 134 },
        { Reader, "", "", "e6", "GetStdHandle -10 -> 10|_read 0 4096 -> -1|_get_doserrno -> 6|_write 2 33 -> 33", "", CannotRead, 134 },
        { WriteThenRead, "", "", "e5", "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 6 -> 6|GetStdHandle -10 -> 10|_read 0 4096 -> -1|_get_doserrno -> 5|_write 2 33 -> 33", "start ", CannotRead, 134 },
        { Reader, "probe=fails", "", "", "GetStdHandle -10 -> 10|_read 0 4096 -> 2|GetStdHandle -11 -> 11|WriteFile 11 0 -> 0", "", "", 0 },
    };

    private const string ReaderOutput = "GetStdHandle -11 -> 11|WriteFile 11 0 -> 1";

    /// <summary>The fake writes the message as it is; the real C runtime writes "\r\n" for its end.</summary>
    private const string CannotWrite = "safesharp: cannot write the output\n";

    private const string CannotRead = "safesharp: cannot read the input\n";

    private const string Writer = "static class Program { static int Main() { System.Console.Write(\"abcdefghij\"); return 7; } }";

    private const string TwoWrites = "static class Program { static int Main() { System.Console.Write(\"abc\"); System.Console.Write(\"defg\"); return 7; } }";

    private const string WriteNothing = "static class Program { static int Main() { System.Console.Write(\"\"); return 7; } }";

    private const string Failure = "static class Program { static int Divide(int a, int b) { return a / b; } static int Main() { return Divide(1, 0); } }";

    private const string ErrorAndFailure = "using System; static class Program { static int Main() { int zero = 0; Console.Error.WriteLine(\"e1\"); Console.Write('o'); Console.Error.WriteLine('e'); return 1 / zero; } }";

    /// <summary>Everything that ADR-0045 asks the system for.</summary>
    private const string Surroundings = """
        using System;
        using System.Diagnostics;
        static class Program
        {
            static void Show(string? text)
            {
                if (text == null) { Console.Write("null|"); return; }
                foreach (char c in text) { Console.Write((int)c); Console.Write(' '); }
                Console.Write('|');
            }

            static int Main(string[] args)
            {
                foreach (string argument in args) { Show(argument); }
                Console.WriteLine();
                Show(Environment.GetEnvironmentVariable("SS_ONE"));
                Show(Environment.GetEnvironmentVariable("ss_one"));
                Show(Environment.GetEnvironmentVariable("SS_ÄÖ"));
                Show(Environment.GetEnvironmentVariable("SS_äö"));
                Show(Environment.GetEnvironmentVariable("SS_EMPTY"));
                Show(Environment.GetEnvironmentVariable("SS_ON"));
                Show(Environment.GetEnvironmentVariable("SS_ONE=1"));
                Show(Environment.GetEnvironmentVariable("=C:"));
                Show(Environment.GetEnvironmentVariable(""));
                Console.WriteLine();
                Console.WriteLine(Environment.TickCount64);
                Console.WriteLine(Stopwatch.GetTimestamp());
                Console.WriteLine(Stopwatch.Frequency);
                Console.WriteLine(Environment.ProcessorCount);
                Environment.Exit(args.Length);
                return 99;
            }
        }
        """;

    /// <summary>The arguments and the environment are UTF-16, and the names of variables have no case.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void The_surroundings_of_a_program_are_read(int level)
    {
        HostTarget.RequireLinux("the module of Windows runs on Linux, with a fake of the C runtime and kernel32");
        using var directory = new TempDirectory();
        var run = NativeProgram.Run(
            Executable(Surroundings, level), ["a", "", "ä\ud83d\ude00", "b c"], NativeProgram.TimeLimit, directory.Root,
            environment =>
            {
                environment["FAKE_LOG"] = directory.PathOf("calls.log");
                environment["SS_ONE"] = "1=2";
                environment["SS_EMPTY"] = "";
                environment["SS_Äö"] = "\uffff";
            });
        Assert.Equal(
            (4, "97 ||228 55357 56832 |98 32 99 |\r\n49 61 50 |49 61 50 |65535 |65535 ||null|null|null|null|\r\n123456789012\r\n5000000000\r\n10000000\r\n4\r\n", ""),
            (run.ExitCode, run.StandardOutput, run.StandardError));
    }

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
    /// Each scenario at O0 and O3. "output=0", "output=-1", "input=0" and "input=-1" give the handle that GetStdHandle
    /// returns, and "probe=fails" makes the WriteFile of zero bytes fail. Results of _write and _read: "eN" fails with
    /// _doserrno N, "zero" returns 0, a number writes that many bytes, "twice" writes all and returns twice the count.
    /// Each call that the script does not mention writes or reads the real descriptor.
    /// </summary>
    [Theory]
    [MemberData(nameof(Scenarios))]
    public void The_runtime_handles_every_result_of_the_system(
        string source, string system, string writes, string reads, string calls, string output, string error, int status)
    {
        HostTarget.RequireLinux("the module of Windows runs on Linux, with a fake of the C runtime and kernel32");
        foreach (int level in new[] { 0, 3 })
        {
            using var directory = new TempDirectory();
            string log = directory.PathOf("calls.log");

            var run = NativeProgram.Run(Executable(source, level), [], NativeProgram.TimeLimit, directory.Root, environment =>
            {
                foreach (string setting in system.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] parts = setting.Split('=');
                    environment[$"FAKE_{parts[0].ToUpperInvariant()}"] = parts[1];
                }

                environment["FAKE_WRITES"] = writes;
                environment["FAKE_READS"] = reads;
                environment["FAKE_LOG"] = log;
            }, input: "xy"u8.ToArray());

            string[] recorded = File.Exists(log) ? File.ReadAllLines(log) : [];
            Assert.Equal((status, output, error, false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
            Assert.Equal(calls.Split('|'), recorded);
        }
    }

    /// <summary>After \r, the runtime of Windows looks at the next byte, which can be the end of the input, see ADR-0033.</summary>
    [Theory]
    [InlineData("x\r", "x|none|none")]
    [InlineData("x\r\n", "x|none|none")]
    [InlineData("x\r\ny", "x|y|none")]
    [InlineData("x\ry\r", "x|y|none")]
    [InlineData("\r\r\n", "||none")]
    [InlineData("", "none|none|none")]
    public void Lines_are_read(string input, string output)
    {
        HostTarget.RequireLinux("the module of Windows runs on Linux, with a fake of the C runtime and kernel32");
        const string Source = """
            using System;
            static class Program
            {
                static string Next() => Console.ReadLine() ?? "none";

                static void Main() { Console.Write(Next() + "|" + Next() + "|" + Next()); }
            }
            """;
        foreach (int level in new[] { 0, 3 })
        {
            using var directory = new TempDirectory();
            var run = NativeProgram.Run(
                Executable(Source, level), [], NativeProgram.TimeLimit, directory.Root,
                environment => environment["FAKE_LOG"] = directory.PathOf("calls.log"),
                input: System.Text.Encoding.ASCII.GetBytes(input));
            Assert.Equal((0, output, "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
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

    /// <summary>ADR-0033: the seed of the hashes of strings, from two numbers of the C runtime.</summary>
    [Theory]
    [InlineData("", "rand_s -> 0|rand_s -> 0", 7)]
    [InlineData("zero,zero", "rand_s -> 0|rand_s -> 0", 7)]
    [InlineData("einval", "rand_s -> 22|rand_s -> 0|_write 2 35 -> 35", 134)]
    [InlineData("zero,einval", "rand_s -> 0|rand_s -> 22|_write 2 35 -> 35", 134)]
    public void The_seed_of_hashes_is_taken_once_from_the_system(string randoms, string calls, int status)
    {
        HostTarget.RequireLinux("the module of Windows runs on Linux, with a fake of the C runtime and kernel32");
        foreach (int level in new[] { 0, 3 })
        {
            using var directory = new TempDirectory();
            string log = directory.PathOf("calls.log");

            var run = NativeProgram.Run(Executable(Hasher, level), [], NativeProgram.TimeLimit, directory.Root, environment =>
            {
                environment["FAKE_RANDOMS"] = randoms;
                environment["FAKE_LOG"] = log;
            });

            Assert.Equal((status, "a", status == 7 ? "" : "safesharp: cannot get random bytes\n"), (run.ExitCode, run.StandardOutput, run.StandardError));
            Assert.Equal(("GetStdHandle -11 -> 11|WriteFile 11 0 -> 1|_write 1 1 -> 1|" + calls).Split('|'), File.ReadAllLines(log));
        }
    }

    /// <summary>The fake must not replace a function of glibc: the modules of Windows call no other than calloc and free.</summary>
    [Fact]
    public void The_fake_replaces_exactly_what_the_module_declares()
    {
        string[] declared = new[] { WriteThenRead, Hasher, Surroundings }.SelectMany(source =>
        {
            var compiled = RoslynFrontend.Compile("p.cs", source);
            Assert.Empty(compiled.Diagnostics);
            return LlvmEmitter.Emit(compiled.Program!, "p.cs", NativeTarget.WindowsX64).Split('\n').Where(line => line.StartsWith("declare ", StringComparison.Ordinal));
        }).Except(["declare ptr @calloc(i64, i64)", "declare void @free(ptr)"]).Order(StringComparer.Ordinal).ToArray(); // The same functions in both systems.

        Assert.Equal(
            new[]
            {
                "declare i32 @_write(i32, ptr, i32)", "declare i32 @_read(i32, ptr, i32)", "declare void @_exit(i32)",
                "declare i32 @_setmode(i32, i32)", "declare i32 @SetThreadStackGuarantee(ptr)", "declare ptr @GetStdHandle(i32)",
                "declare i32 @WriteFile(ptr, ptr, i32, ptr, ptr)", "declare i32 @_get_doserrno(ptr)",
                "declare i32 @rand_s(ptr)", "declare ptr @GetEnvironmentStringsW()", "declare i32 @FreeEnvironmentStringsW(ptr)",
                "declare i32 @CompareStringOrdinal(ptr, i32, ptr, i32, i32)", "declare i64 @GetTickCount64()",
                "declare i32 @QueryPerformanceCounter(ptr)", "declare i32 @QueryPerformanceFrequency(ptr)",
                "declare ptr @GetCurrentProcess()", "declare i32 @GetProcessAffinityMask(ptr, ptr, ptr)",
            }.Order(StringComparer.Ordinal),
            declared);
    }

    private static readonly ConcurrentDictionary<(string, int), Lazy<string>> Built = new();

    /// <summary>Each program once at each level: the scenarios differ only in what the fake returns.</summary>
    private static string Executable(string source, int level) =>
        Built.GetOrAdd((source, level), key => new Lazy<string>(() => Build(key.Item1, key.Item2))).Value;

    /// <summary>The pipeline of NativeBackend for Linux, on the module of Windows with the header of the Linux module.</summary>
    internal static string Build(string source, int level, string fakeSystem = FakeWindows)
    {
        var compiled = RoslynFrontend.Compile("p.cs", source);
        Assert.Empty(compiled.Diagnostics);
        string windows = LlvmEmitter.Emit(compiled.Program!, "p.cs", NativeTarget.WindowsX64);
        string linux = LlvmEmitter.Emit(compiled.Program!, "p.cs", NativeTarget.LinuxX64);
        foreach (string start in new[] { "target datalayout = ", "target triple = " })
        {
            windows = windows.Replace(Line(windows, start), Line(linux, start), StringComparison.Ordinal);
        }

        var directory = new TempDirectory();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => directory.Dispose();
        string module = directory.Write("p.ll", windows);
        var toolchain = NativeToolchain.Locate();
        if (level == 3)
        {
            LinuxRuntimeTests.Tool(directory, toolchain.Opt, "-passes=default<O3>", "-S", module, "-o", module);
        }

        LinuxRuntimeTests.Tool(directory, toolchain.Llc, $"-O{level}", "-filetype=obj", "-relocation-model=pic", module, "-o", directory.PathOf("p.o"));
        string fake = directory.Write("fake.c", fakeSystem);
        return LinuxRuntimeTests.Gcc(directory, ["-pie", "-Wall", "-Werror", .. windows.Contains("@wmain(", StringComparison.Ordinal) ? new[] { "-DWIDE" } : [], "-o", directory.PathOf("p"), directory.PathOf("p.o"), fake]);
    }

    private static string Line(string module, string start) =>
        module.Split('\n').Single(line => line.StartsWith(start, StringComparison.Ordinal));

    /// <summary>
    /// Fakes of the functions of the C runtime and kernel32 that the module of Windows declares, with their types on
    /// Windows x64: <c>unsigned long</c> has 32 bits there. Real writes and reads go to the system directly.
    /// </summary>
    private const string FakeWindows = """
        #define _GNU_SOURCE
        #include <fcntl.h>
        #include <stdarg.h>
        #include <stdio.h>
        #include <stdlib.h>
        #include <string.h>
        #include <sys/syscall.h>
        #include <unistd.h>

        /* The fake itself failed; 99 is no status of a SafeSharp program. */
        static void broken(void) { _exit(99); }

        /* _doserrno: a call that succeeds does not change it, as in the C runtime. 7777 until a call fails. */
        static unsigned int system_error = 7777;
        static int writes, reads, randoms;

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

        /* Fails with the code of an action "eN", and returns 1; otherwise 0. */
        static int failed(const char *name)
        {
            if (name[0] != 'e') return 0;
            char *end;
            unsigned long code = strtoul(name + 1, &end, 10);
            if (end == name + 1 || *end != 0) broken();
            system_error = (unsigned int)code;
            return 1;
        }

        void *GetStdHandle(int device)
        {
            const char *variable = device == -11 ? "FAKE_OUTPUT" : device == -10 ? "FAKE_INPUT" : device == -12 ? "FAKE_ERROR" : NULL;
            if (variable == NULL) broken();
            const char *value = getenv(variable);
            long handle = value != NULL ? strtol(value, NULL, 10) : -device;
            record("GetStdHandle %d -> %ld\n", device, handle);
            return (void *)handle;
        }

        int WriteFile(void *handle, const void *bytes, unsigned int count, unsigned int *written, void *overlapped)
        {
            if (bytes == NULL || written == NULL || overlapped != NULL) broken();
            const char *probe = getenv("FAKE_PROBE");
            int result = probe != NULL && strcmp(probe, "fails") == 0 ? 0 : 1;
            *written = 0;
            record("WriteFile %ld %u -> %d\n", (long)handle, count, result);
            return result;
        }

        int _get_doserrno(unsigned int *value)
        {
            if (value == NULL) broken();
            *value = system_error;
            record("_get_doserrno -> %u\n", system_error);
            return 0;
        }

        /* Two halves of a seed; "zero" gives zeros, which the runtime must not take for a missing one. */
        int rand_s(unsigned int *value)
        {
            char buffer[32];
            const char *name = action("FAKE_RANDOMS", randoms++, buffer, sizeof buffer);
            if (value == NULL) broken();
            int result = name != NULL && strcmp(name, "einval") == 0 ? 22 : 0;
            *value = name != NULL && strcmp(name, "zero") == 0 ? 0 : 0x5A5A5A5A;
            record("rand_s -> %d\n", result);
            return result;
        }

        /* UTF-8, which must be right, to UTF-16 with a zero at its end. Returns what follows. */
        static unsigned short *widen(const char *text, unsigned short *to)
        {
            const unsigned char *at = (const unsigned char *)text;
            while (*at != 0)
            {
                unsigned int first = *at++;
                int more = first < 0x80 ? 0 : first < 0xE0 ? 1 : first < 0xF0 ? 2 : 3;
                unsigned int point = more == 0 ? first : first & (0x3Fu >> more);
                for (; more > 0; more--) point = point << 6 | (*at++ & 0x3Fu);
                if (point < 0x10000) { *to++ = (unsigned short)point; continue; }
                *to++ = (unsigned short)(0xD7C0 + (point >> 10));
                *to++ = (unsigned short)(0xDC00 + (point & 0x3FF));
            }

            *to++ = 0;
            return to;
        }

        /* The variables of the test, after one of those that Windows has for the folder of a drive. */
        void *GetEnvironmentStringsW(void)
        {
            static unsigned short block[4096];
            unsigned short *to = widen("=C:=C:\\folder", block);
            for (char **entry = environ; *entry != NULL; entry++)
            {
                if (strncmp(*entry, "SS_", 3) == 0) to = widen(*entry, to);
            }

            *to = 0;
            return block;
        }

        int FreeEnvironmentStringsW(void *block) { (void)block; broken(); return 0; }

        static int upper(int c) { return (c >= 'a' && c <= 'z') || (c >= 0xE0 && c <= 0xFE && c != 0xF7) ? c - 32 : c; }

        int CompareStringOrdinal(const unsigned short *left, int left_count, const unsigned short *right, int right_count, int ignore_case)
        {
            if (left_count != 1 || right_count != 1 || ignore_case != 1) broken();
            int difference = upper(*left) - upper(*right);
            return difference < 0 ? 1 : difference == 0 ? 2 : 3;
        }

        unsigned long long GetTickCount64(void) { return 123456789012; }
        int QueryPerformanceCounter(long long *value) { *value = 5000000000; return 1; }
        int QueryPerformanceFrequency(long long *value) { *value = 10000000; return 1; }
        void *GetCurrentProcess(void) { return (void *)-1; }
        int GetProcessAffinityMask(void *process, unsigned long long *own, unsigned long long *all)
        {
            if (process != (void *)-1) broken();
            *own = 0x2D;
            *all = 0xFF;
            return 1;
        }

        #ifdef WIDE
        int wmain(int count, unsigned short **arguments);

        int main(int count, char **arguments)
        {
            static unsigned short text[4096];
            static unsigned short *wide[64];
            unsigned short *to = text;
            for (int i = 0; i < count; i++) { wide[i] = to; to = widen(arguments[i], to); }
            return wmain(count, wide);
        }
        #endif

        /* Fails, which the program must ignore (ADR-0010). */
        int SetThreadStackGuarantee(unsigned int *size)
        {
            if (size == NULL || *size != 20480) broken();
            return 0;
        }

        int _setmode(int descriptor, int mode)
        {
            if (descriptor < 0 || descriptor > 2 || (mode != 0x8000 && (descriptor != 2 || mode != 0x4000))) broken();
            return 0x4000;
        }

        int _write(int descriptor, const void *bytes, unsigned int count)
        {
            char buffer[32];
            const char *name = action("FAKE_WRITES", writes++, buffer, sizeof buffer);
            long result;
            if (name == NULL) result = syscall(SYS_write, descriptor, bytes, count);
            else if (failed(name)) result = -1;
            else if (strcmp(name, "zero") == 0) result = 0;
            else if (strcmp(name, "twice") == 0)
            {
                if (syscall(SYS_write, descriptor, bytes, count) != count) broken();
                result = 2 * (long)count;
            }
            else
            {
                size_t part = strtoul(name, NULL, 10);
                result = syscall(SYS_write, descriptor, bytes, part < count ? part : count);
            }

            record("_write %d %u -> %ld\n", descriptor, count, result);
            return (int)result;
        }

        int _read(int descriptor, void *bytes, unsigned int count)
        {
            char buffer[32];
            const char *name = action("FAKE_READS", reads++, buffer, sizeof buffer);
            long result;
            if (name == NULL) result = syscall(SYS_read, descriptor, bytes, count);
            else if (failed(name)) result = -1;
            else if (strcmp(name, "zero") == 0) result = 0;
            else broken();
            record("_read %d %u -> %ld\n", descriptor, count, result);
            return (int)result;
        }

        """;
}
