using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// What .NET does with characters outside of ASCII depends on the code page of the console. A native program fails
/// instead of writing or reading something else, see ADR-0011. There is no result of .NET to compare with.
/// </summary>
public class TextTests
{
    private static readonly string Failure = $"safesharp: character outside of ASCII{HostTarget.LineEnd}";

    private const string Echo = """
        using System;
        static class Program
        {
            static int Main()
            {
                int c = Console.Read();
                while (c != -1)
                {
                    Console.Write((char)c);
                    c = Console.Read();
                }
                return 3;
            }
        }
        """;

    public static TheoryData<int> Levels => [0, 3];

    public static TheoryData<int, int> UnsupportedCharacters => Combine(128, 0xE9, 0xFF, 0x100, 0x141, 0xD800, 0xFFFF);

    public static TheoryData<int, int> UnsupportedBytes => Combine(0x80, 0xE9, 0xFF);

    [Theory]
    [MemberData(nameof(Levels))]
    public void Every_ascii_character_is_read_and_written(int level)
    {
        byte[] bytes = [.. Enumerable.Range(0, 128).Select(i => (byte)i)];

        var run = Run(Echo, level, bytes);

        Assert.Equal((3, new string([.. bytes.Select(b => (char)b)]), ""), (run.ExitCode, run.StandardOutput, run.StandardError));
    }

    /// <summary>
    /// The runtime converts a string in chunks of 256 bytes. Strings shorter than one chunk, of exactly one, one byte
    /// longer, of two, and of several with a rest, all of ASCII, are written as .NET writes them. No fixture writes 256
    /// characters at once.
    /// </summary>
    [Theory]
    [InlineData(255)]
    [InlineData(256)]
    [InlineData(257)]
    [InlineData(512)]
    [InlineData(700)]
    public void Long_strings_are_written_whole(int length)
    {
        using var directory = new TempDirectory();
        string text = string.Concat(Enumerable.Range(0, length).Select(i => (char)('a' + i % 26)));
        string source = directory.Write("p.cs", $$"""static class Program { static int Main() { System.Console.Write("{{text}}"); return 3; } }""");

        var result = DifferentialResult.Run(source);

        Assert.Equal($"exit 3, output '{text}'", result.Managed);
        Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
    }

    [Theory]
    [MemberData(nameof(UnsupportedCharacters))]
    public void Writing_another_character_fails(int level, int character)
    {
        string source = $$"""
            using System;
            static class Program
            {
                static int Main()
                {
                    Console.Write("before ");
                    Console.Write((char){{character}});
                    Console.Write("after");
                    return 0;
                }
            }
            """;

        var run = Run(source, level, []);

        Assert.Equal((LlvmEmitter.FailureStatus, "before ", Failure), (run.ExitCode, run.StandardOutput, run.StandardError));
    }

    /// <summary>The whole text is checked before any of it is written, however it is made and however long it is.</summary>
    [Theory]
    [InlineData(0, "text")]
    [InlineData(3, "text")]
    [InlineData(0, "text + 'x'")]
    [InlineData(3, "$\"abc{'x'}{text}\"")]
    [InlineData(0, "$\"abc{(char)233}def\"")]
    [InlineData(3, "$\"abc{(char)233}def\"")]
    public void Nothing_of_a_text_with_another_character_is_written(int level, string text)
    {
        string source = $$"""
            using System;
            static class Program
            {
                static int Main()
                {
                    string text = new string('a', 299) + (char)233;
                    Console.Write("before ");
                    Console.Write({{text}});
                    return 0;
                }
            }
            """;

        var run = Run(source, level, []);

        Assert.Equal((LlvmEmitter.FailureStatus, "before ", Failure), (run.ExitCode, run.StandardOutput, run.StandardError));
    }

    [Theory]
    [MemberData(nameof(UnsupportedBytes))]
    public void Reading_another_character_fails(int level, int value)
    {
        var run = Run(Echo, level, [(byte)'a', (byte)'b', (byte)value, (byte)'c']);

        Assert.Equal((LlvmEmitter.FailureStatus, "ab", Failure), (run.ExitCode, run.StandardOutput, run.StandardError));
    }

    /// <summary>The byte after \r is looked at, but only reading it is a failure, see ADR-0033.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Another_character_after_the_end_of_a_line_fails_when_it_is_read(int level)
    {
        const string Source = """
            using System;
            static class Program
            {
                static void Main()
                {
                    Console.Write(Console.ReadLine() ?? "none");
                    Console.Write(Console.ReadLine() ?? "none");
                }
            }
            """;
        byte[] input = [.. "a\rb\r"u8, 0xC3, .. "c\n"u8];

        var run = Run(Source, level, input);
        Assert.Equal((0, "ab", ""), (run.ExitCode, run.StandardOutput, run.StandardError));

        run = Run(Source.Replace("Main()\n    {", "Main()\n    {\n        Console.ReadLine();", StringComparison.Ordinal), level, input);
        Assert.Equal((LlvmEmitter.FailureStatus, "b", Failure), (run.ExitCode, run.StandardOutput, run.StandardError));
    }

    /// <summary>The runtime reads 4,096 bytes at once.</summary>
    [Theory]
    [InlineData(4094)]
    [InlineData(4095)]
    [InlineData(4096)]
    public void Lines_can_end_at_the_border_of_the_buffer(int length)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", """
            using System;
            static class Program
            {
                static int Main()
                {
                    string first = Console.ReadLine() ?? "";
                    string second = Console.ReadLine() ?? "";
                    Console.Write(first.Length + " " + second + Console.Read() + " " + (Console.ReadLine() ?? "none"));
                    return 0;
                }
            }
            """);

        foreach (string end in new[] { "\n", "\r", "\r\n" })
        {
            var result = DifferentialResult.Run(source, new string('a', length) + end + "b" + end + end);
            Assert.StartsWith($"exit 0, output '{length} b{(end == "\n" ? 10 : 13)} ", result.Managed);
            Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
        }
    }

    private static TheoryData<int, int> Combine(params int[] values)
    {
        var data = new TheoryData<int, int>();
        foreach (int value in values)
        {
            data.Add(0, value);
            data.Add(3, value);
        }

        return data;
    }

    private static ProcessResult Run(string source, int level, byte[] input)
    {
        using var directory = new TempDirectory();
        string executable = SafeSharpCli.Build(directory.Write("p.cs", source), directory.PathOf("p.exe"), level);
        return NativeProgram.RequireFinished(executable, NativeProgram.Run(executable, [], NativeProgram.TimeLimit, input: input));
    }
}
