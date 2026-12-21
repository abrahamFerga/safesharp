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

    [Theory]
    [MemberData(nameof(UnsupportedBytes))]
    public void Reading_another_character_fails(int level, int value)
    {
        var run = Run(Echo, level, [(byte)'a', (byte)'b', (byte)value, (byte)'c']);

        Assert.Equal((LlvmEmitter.FailureStatus, "ab", Failure), (run.ExitCode, run.StandardOutput, run.StandardError));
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
        return NativeProgram.RequireFinished(executable, ProcessRunner.Run(executable, [], NativeProgram.TimeLimit, input: input));
    }
}
