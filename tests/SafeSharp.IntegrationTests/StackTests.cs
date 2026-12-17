using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Recursion uses the stack of the operating system, which ends a program that needs more, see ADR-0010.</summary>
public class StackTests
{
    private const int StackOverflow = unchecked((int)0xC00000FD);

    public static TheoryData<int> Levels => [0, 3];

    /// <summary>The object and the array must be freed after the call, so no optimization turns the recursion into a loop.</summary>
    private const string Recursive = """
        using System;
        sealed class Box { public int Value; }
        struct Large { public long A, B, C, D, E, F, G, H; public long Sum() => A + B + C + D + E + F + G + H; }
        static class Program
        {
            static long Deep(int n, int end, Large large)
            {
                var box = new Box { Value = n };
                var items = new int[2];
                items[n & 1] = 1;
                large.A += n;
                large.H = large.A ^ large.H;
                long below = n == end ? 0 : Deep(n + 1, end, large);
                return below + box.Value + items[1] + (large.Sum() & 15);
            }

            static int Main()
            {
                Console.WriteLine("start");
                Console.WriteLine(Deep(0, END, default));
                return 7;
            }
        }
        """;

    [Fact]
    public void Deep_recursion_works()
    {
        using var directory = new TempDirectory();
        var result = DifferentialResult.Run(directory.Write("p.cs", Recursive.Replace("END", "4000", StringComparison.Ordinal)));

        Assert.StartsWith("exit 7,", result.Managed);
        Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
    }

    /// <summary>Not compared with .NET, whose stack is smaller.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Very_deep_recursion_works(int level)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Recursive.Replace("END", "50000", StringComparison.Ordinal));
        string executable = SafeSharpCli.Build(source, directory.PathOf("p.exe"), level);

        var run = ProcessRunner.Run(executable, [], NativeProgram.TimeLimit);

        Assert.Equal((7, "", false), (run.ExitCode, run.StandardError, run.TimedOut));
    }

    /// <summary>Every call touches the guard page at the end of the stack before anything behind it.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Unlimited_recursion_ends_the_program(int level)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Recursive.Replace("END", "-1", StringComparison.Ordinal));
        string executable = SafeSharpCli.Build(source, directory.PathOf("p.exe"), level);

        var run = ProcessRunner.Run(executable, [], NativeProgram.TimeLimit);

        Assert.Equal((StackOverflow, "start\r\n", "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
    }

    /// <summary>
    /// A frame of more than one page could skip the guard page, if nothing touched its pages in order. LLVM turns simpler
    /// recursions into loops, which then never end.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Unlimited_recursion_with_large_frames_ends_the_program(int level)
    {
        using var directory = new TempDirectory();
        string fields = string.Join(", ", Enumerable.Range(0, 1000).Select(i => $"F{i}"));
        string source = directory.Write("p.cs", $$"""
            struct Huge { public long {{fields}}; }
            static class Program
            {
                static long Deep(int n, Huge huge)
                {
                    huge.F999 += n;
                    var copy = huge;
                    copy.F0 = Deep(n + 1, huge) * 3;
                    return copy.F0 ^ (copy.F999 + huge.F500);
                }

                static int Main() => (int)Deep(0, default);
            }
            """);
        string executable = SafeSharpCli.Build(source, directory.PathOf("p.exe"), level);

        var run = ProcessRunner.Run(executable, [], NativeProgram.TimeLimit);

        Assert.Equal((StackOverflow, "", "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
    }
}
