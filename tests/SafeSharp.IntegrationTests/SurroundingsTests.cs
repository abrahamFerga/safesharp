using System.Diagnostics;
using System.Text;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>ADR-0045: what a program gets from outside and gives back, compared with .NET.</summary>
public class SurroundingsTests
{
    public static TheoryData<int> Levels => [0, 3];

    /// <summary>Every UTF-16 unit of every argument, so that nothing is lost in the output.</summary>
    private const string ShowArguments = """
        using System;
        static class Program
        {
            static int Main(string[] args)
            {
                Console.WriteLine(args.Length);
                foreach (string argument in args)
                {
                    Console.Write(argument.Length);
                    foreach (char c in argument) { Console.Write(' '); Console.Write((int)c); }
                    Console.WriteLine();
                }

                return args.Length;
            }
        }
        """;

    private const string ShowVariables = """
        using System;
        static class Program
        {
            static void Show(string name)
            {
                string? value = Environment.GetEnvironmentVariable(name);
                if (value == null) { Console.WriteLine("null"); return; }
                Console.Write(value.Length);
                foreach (char c in value) { Console.Write(' '); Console.Write((int)c); }
                Console.WriteLine();
            }

            static void Main()
            {
                Show("SS_PLAIN");
                Show("ss_plain");
                Show("SS_PLAI");
                Show("SS_PLAIN2");
                Show("SS_TEXT");
                Show("SS_EMPTY");
                Show("SS_EQUALS");
                Show("SS_EQUALS=a");
                Show("SS_Ä😀");
                Show("SS_\ud83d");
                Show("");
                Show("=");
                Show("SS_PLAIN\0rest");
                Show("\0");
                Show("SS_BYTES");
            }
        }
        """;

    /// <summary>The managed program and both native ones, which only differ in how they are started.</summary>
    private static (string Managed, string[] Native) Build(TempDirectory directory, string source)
    {
        string path = directory.Write("p.cs", source);
        string assembly = directory.PathOf("p.dll");
        var compilation = ManagedOracle.Compile(path, assembly);
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        return (assembly, [.. new[] { 0, 3 }.Select(level => SafeSharpCli.Build(path, directory.PathOf($"p{level}.exe"), level))]);
    }

    private static ProcessResult Managed(string assembly, IEnumerable<string> arguments, Action<IDictionary<string, string?>>? environment = null) =>
        NativeProgram.RequireFinished(assembly, ProcessRunner.Run(
            ManagedOracle.DotNet, [.. ManagedOracle.CommandInHost(assembly)[1..], .. arguments], NativeProgram.TimeLimit, null, environment, NativeProgram.Text));

    private static void AssertSame(string source, string[] arguments, Action<IDictionary<string, string?>>? environment = null)
    {
        using var directory = new TempDirectory();
        var (assembly, native) = Build(directory, source);
        var expected = Managed(assembly, arguments, environment);
        Assert.NotEqual("", expected.StandardOutput);
        Assert.All(native, program => Assert.Equal(
            expected, NativeProgram.RequireFinished(program, NativeProgram.Run(program, arguments, NativeProgram.TimeLimit, configureEnvironment: environment))));
    }

    [Theory]
    [InlineData]
    [InlineData("")]
    [InlineData("a", "", "b c", " ", "")]
    [InlineData("ä", "\ud83d\ude00", "\uffff", "a\tb", "\"quoted\"", "back\\slash\\", "\\\"", "'", "*", "$HOME", "%PATH%", "--help", "@file")]
    public void Arguments_are_those_of_dotnet(params string[] arguments) => AssertSame(ShowArguments, arguments);

    /// <summary>The text of these numbers comes from a method of the library, before anything is written.</summary>
    [Fact]
    public void Floating_point_numbers_on_the_error_stream_are_those_of_dotnet() => AssertSame(
        """
        using System;

        static class Program
        {
            static void Main()
            {
                double third = 1.0 / 3;
                Console.Error.WriteLine(third);
                Console.Error.Write(0.1f);
                Console.Write(third);
                Console.Error.WriteLine($"{(float)third:F2} {1e300} {third - third}");
            }
        }
        """,
        []);

    [Fact]
    public void Many_and_long_arguments_arrive()
    {
        AssertSame(ShowArguments, [.. Enumerable.Range(0, 200).Select(i => new string((char)('a' + i % 26), i))]);
        AssertSame(ShowArguments, [new string('ä', 10000), new string('x', 10000)]);
    }

    /// <summary>
    /// Bytes that are not UTF-8, which only a system with bytes as arguments has. .NET decodes them with a decoder of its own, and
    /// xargs passes them as they are.
    /// </summary>
    [Fact]
    public void Arguments_of_any_bytes_are_decoded_as_on_dotnet()
    {
        HostTarget.RequireLinux("arguments that are not text");
        byte[] units = [0x41, 0x7F, 0x80, 0x8F, 0x90, 0x9F, 0xA0, 0xBF, 0xC0, 0xC1, 0xC2, 0xDF, 0xE0, 0xE1, 0xED, 0xEF, 0xF0, 0xF1, 0xF4, 0xF5, 0xFF];
        var sequences = new List<byte[]>();
        foreach (byte a in units)
        {
            sequences.Add([a]);
            foreach (byte b in units)
            {
                sequences.Add([a, b]);
                foreach (byte c in units)
                {
                    sequences.Add([a, b, c]);
                    if (a >= 0xE0)
                    {
                        sequences.AddRange(new byte[] { 0x41, 0x80, 0xBF, 0xC2, 0xF1 }.Select(d => new[] { a, b, c, d }));
                    }
                }
            }
        }

        byte[] input = [.. sequences.SelectMany(s => s.Append((byte)0))];
        using var directory = new TempDirectory();
        var (assembly, native) = Build(directory, ShowArguments);
        var expected = Pass(ManagedOracle.CommandInHost(assembly));
        Assert.True(expected.StandardOutput.Length > 100000, expected.AllOutput);
        Assert.All(native, program => Assert.True(expected == Pass([program]), "the output of the native program differs"));

        // In groups, so that all together fit into the space that the system has for arguments.
        ProcessResult Pass(string[] command) => NativeProgram.RequireFinished(command[^1], ProcessRunner.Run(
            "xargs", ["-0", "-n", "5000", .. command], NativeProgram.TimeLimit, outputEncoding: NativeProgram.Text, input: input));
    }

    /// <summary>The program gets the command line of Windows as a whole and splits it itself, as the host of .NET does.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("a b  c\td")]
    [InlineData("\"a b\" c\"d e\"f \"\" \"g")]
    [InlineData(@"\\ \"" \\"" x\\\""y "" \\\""z\\"" end\")]
    [InlineData("\"a\"\"b\" \"\"\"c\"\"\" d\"\"e")]
    [InlineData("^ % ' * ? ä \ud83d\ude00 \ud83d")]
    public void Windows_command_lines_are_split_as_on_dotnet(string commandLine)
    {
        HostTarget.RequireWindows("the program splits its command line");
        using var directory = new TempDirectory();
        var (assembly, native) = Build(directory, ShowArguments);
        string[] host = ManagedOracle.CommandInHost(assembly);
        string expected = Start(host[0], $"{string.Join(' ', host[1..].Select(a => $"\"{a}\""))} {commandLine}");
        Assert.NotEqual("", expected);
        Assert.All(native, program => Assert.Equal(expected, Start(program, commandLine)));

        static string Start(string program, string arguments)
        {
            using var process = Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = NativeProgram.Text })!;
            string output = process.StandardOutput.ReadToEnd();
            Assert.True(process.WaitForExit(NativeProgram.TimeLimit));
            return $"{process.ExitCode} {output}";
        }
    }

    [Fact]
    public void Environment_variables_are_those_of_dotnet() =>
        AssertSame(ShowVariables, [], environment =>
        {
            environment["SS_PLAIN"] = "plain";
            environment["SS_TEXT"] = "ä \ud83d\ude00 \uffff";
            environment["SS_EMPTY"] = "";
            environment["SS_EQUALS"] = "a=b=";
            environment["SS_Ä\ud83d\ude00"] = "name";
        });

    /// <summary>What no C# program can set for another one: names twice, entries without '=', and bytes that are not UTF-8.</summary>
    [Fact]
    public void Unusual_environments_are_read_as_on_dotnet()
    {
        HostTarget.RequireLinux("an environment of bytes");
        using var directory = new TempDirectory();
        var (assembly, native) = Build(directory, ShowVariables);
        var expected = Run(ManagedOracle.CommandInHost(assembly));
        Assert.Contains("65533", expected.StandardOutput);
        Assert.All(native, program => Assert.Equal(expected, Run([program])));

        // The shell of the system passes on the bytes that printf writes.
        static ProcessResult Run(string[] command) => NativeProgram.RequireFinished(command[^1], ProcessRunner.Run(
            "/bin/sh",
            ["-c", "SS_BYTES=\"$(printf 'a\\300\\200\\355\\240\\200b\\360\\237')\" exec \"$@\"", "sh", .. command],
            NativeProgram.TimeLimit,
            outputEncoding: NativeProgram.Text));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(255)]
    [InlineData(300)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Exit_gives_its_status(int status)
    {
        string source = $$"""
            using System;
            static class Program
            {
                static void Main()
                {
                    Console.Write("before\ud83d");
                    Console.Error.Write("error");
                    Environment.Exit({{(status == int.MinValue ? "int.MinValue" : status)}});
                    Console.Write("after");
                }
            }
            """;
        AssertSame(source, []);
    }

    /// <summary>The other threads just stop, wherever they are.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Exit_of_one_thread_ends_all(int level)
    {
        const string Source = """
            using System;
            using SafeSharp;
            struct Work : IWork<string>
            {
                public void Run(int thread, in string shared)
                {
                    if (thread == 1) { Environment.Exit(shared.Length); }
                    while (true) { if (Environment.TickCount64 < 0) { return; } }
                }
            }
            static class Program
            {
                static int Main()
                {
                    var work = new Work();
                    string text = "abc";
                    Threads.Run(3, in work, in text);
                    return 1;
                }
            }
            """;
        using var directory = new TempDirectory();
        string program = SafeSharpCli.Build(directory.Write("p.cs", Source), directory.PathOf("p.exe"), level);
        for (int i = 0; i < 20; i++)
        {
            var run = NativeProgram.Execute(program);
            Assert.Equal((3, "", ""), (run.ExitCode, run.StandardOutput, run.StandardError));
        }
    }

    /// <summary>Each output has its own order and its own half of a surrogate pair.</summary>
    [Fact]
    public void Standard_error_gets_what_dotnet_writes_there() => AssertSame("""
        using System;
        using System.Text;
        static class Program
        {
            static string Loud(string text) { Console.Write("[loud]"); Console.Error.Write("(loud)"); return text; }

            static void Main()
            {
                string? none = null;
                Console.Error.WriteLine("text ä \ud83d\ude00");
                Console.Error.Write('c');
                Console.Error.Write(true);
                Console.Error.WriteLine(-5);
                Console.Error.WriteLine(ulong.MaxValue);
                Console.Error.WriteLine(long.MinValue);
                Console.Error.Write(none);
                Console.Error.WriteLine(none);
                Console.Error.WriteLine();
                Console.Error.WriteLine($"{1}{Loud("a")}{'x'} {false}");
                Console.WriteLine($"{Loud("b")} out");
                Console.Error.Write("\ud83d");
                Console.Write("\ud83d");
                Console.Error.Write("\ude00");
                Console.Write("x");
                Console.Error.Write("\ud83d");
                Console.Write("\ude00");
                Console.Error.WriteLine();
                Console.Error.Write(new StringBuilder("built").Append(1).ToString());
                Console.Error.Write(new string('e', 5000));
                Console.Write(new string('o', 5000));
                Console.Write("end\ud83d");
                Console.Error.Write("end\ud83d");
            }
        }
        """, []);

    /// <summary>One call writes its text as a whole, also if other threads write to the other output.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Threads_write_whole_lines_to_both_outputs(int level)
    {
        const string Source = """
            using System;
            using SafeSharp;
            struct Work : IWork<string>
            {
                public void Run(int thread, in string shared)
                {
                    for (int i = 0; i < 200; i++)
                    {
                        if ((thread + i) % 2 == 0) { Console.WriteLine($"out {thread} {shared}"); } else { Console.Error.WriteLine($"error {thread} {shared}"); }
                    }
                }
            }
            static class Program
            {
                static void Main()
                {
                    var work = new Work();
                    string text = "abcdefghij";
                    Threads.Run(4, in work, in text);
                }
            }
            """;
        using var directory = new TempDirectory();
        var run = NativeProgram.Execute(SafeSharpCli.Build(directory.Write("p.cs", Source), directory.PathOf("p.exe"), level));
        Assert.Equal(0, run.ExitCode);
        Check("out", run.StandardOutput);
        Check("error", run.StandardError);

        static void Check(string name, string text)
        {
            string[] lines = text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(400, lines.Length);
            Assert.All(lines.GroupBy(l => l), g => Assert.Equal(100, g.Count()));
            Assert.Equal(Enumerable.Range(0, 4).Select(i => $"{name} {i} abcdefghij"), lines.Distinct().Order(StringComparer.Ordinal));
        }
    }

    /// <summary>A closed standard error is no error, and one that the system refuses ends the program, as for the standard output.</summary>
    [Theory]
    [InlineData("2>&-", 134, "")]
    [InlineData("2>/dev/full", 134, "")]
    [InlineData("2>/dev/null", 5, "out")]
    public void A_standard_error_that_cannot_be_written_ends_the_program(string redirection, int status, string output)
    {
        HostTarget.RequireLinux("/dev/full and descriptors that are closed");
        using var directory = new TempDirectory();
        string path = directory.Write("p.cs", "using System; static class Program { static int Main() { Console.Error.Write(\"error\"); Console.Write(\"out\"); return 5; } }");
        foreach (int level in new[] { 0, 3 })
        {
            string program = SafeSharpCli.Build(path, directory.PathOf($"p{level}.exe"), level);
            var run = ProcessRunner.Run("/bin/sh", ["-c", $"exec \"$0\" {redirection}", program], NativeProgram.TimeLimit, outputEncoding: NativeProgram.Text);
            Assert.Equal((status, output), (run.ExitCode, run.StandardOutput));
        }
    }
}
