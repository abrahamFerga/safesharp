using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>ADR-0038: threads as processes, many times, because each run can have another order.</summary>
public class ThreadTests
{
    private const int Rounds = 15;

    public static TheoryData<int> Levels => [0, 3];

    /// <summary>
    /// The threads read the lines of the input, and hand each of them round a ring of nodes. Each node has a lock on which a thread
    /// sleeps, inside a class that contains itself. Which thread gets which line depends on the order; the sum does not.
    /// </summary>
    private const string Ring = """
        using System;
        using System.Collections.Generic;
        using SafeSharp;

        sealed class Node
        {
            public Node(int number, Node? next) { Number = number; Next = next; }
            public readonly int Number;
            public readonly Locked<string?> Slot = new Locked<string?>(null);
            public readonly Node? Next;

            public string Take(int number)
            {
                if (number > Number && Next != null)
                {
                    return Next.Take(number);
                }

                var take = new Take();
                Slot.WaitFor(ref take);
                return take.Text ?? "?";
            }

            public void Put(int number, string text)
            {
                if (number > Number && Next != null)
                {
                    Next.Put(number, text);
                    return;
                }

                var put = new Put { Text = text };
                Slot.WaitFor(ref put);
            }
        }

        struct Put : IAttempt<string?>
        {
            public string? Text;
            public bool CanChange(in string? value) => value == null;
            public void Change(ref string? value) { value = Text; }
        }

        struct Take : IAttempt<string?>
        {
            public string? Text;
            public bool CanChange(in string? value) => value != null;
            public void Change(ref string? value) { Text = value; value = null; }
        }

        struct Count : IChange<Dictionary<string, int>>
        {
            readonly string? _text;
            public Count(string text) { _text = text; }
            public void Change(ref Dictionary<string, int> value)
            {
                string text = _text ?? "";
                value.TryGetValue(text, out int old);
                value[text] = old + 1;
            }
        }

        sealed class Shared
        {
            public readonly Node First = Build();
            public readonly Locked<Dictionary<string, int>> Counts = new Locked<Dictionary<string, int>>(new Dictionary<string, int>());

            static Node Build()
            {
                var node = new Node(5, null);
                for (int i = 4; i >= 0; i--)
                {
                    node = new Node(i, node);
                }

                return node;
            }
        }

        struct Work : IWork<Shared>
        {
            // The first thread reads; an empty text ends the others.
            public void Run(int thread, in Shared shared)
            {
                bool ends = false;
                while (!ends)
                {
                    string text = thread == 0 ? Console.ReadLine() ?? "" : shared.First.Take(thread - 1);
                    ends = text == "";
                    if (!ends)
                    {
                        text = $"{text}{(char)('a' + thread)}";
                        var count = new Count(text);
                        shared.Counts.Change(ref count);
                    }

                    if (thread < 5)
                    {
                        shared.First.Put(thread, text);
                    }
                }
            }
        }

        struct Show : IChange<Dictionary<string, int>>
        {
            public void Change(ref Dictionary<string, int> value)
            {
                foreach (var pair in value)
                {
                    Console.WriteLine($"{pair.Key} {pair.Value}");
                }
            }
        }

        static class Program
        {
            static int Main()
            {
                var shared = new Shared();
                var work = new Work();
                Threads.Run(6, in work, in shared);
                var show = new Show();
                shared.Counts.Change(ref show);
                return 0;
            }
        }
        """;

    [Fact]
    public void Threads_that_wait_for_each_other_give_the_result_of_dotnet() =>
        CompareLines(Ring, string.Concat(Enumerable.Range(0, 300).Select(i => $"{i % 40}\n")), lines: 240);

    /// <summary>Several threads read and write at once: no line is lost, mixed with another or given twice.</summary>
    [Fact]
    public void Lines_of_the_console_stay_whole() => CompareLines("""
        using System;
        using SafeSharp;

        struct Work : IWork<string>
        {
            public void Run(int thread, in string shared)
            {
                for (string? line = Console.ReadLine(); line != null; line = Console.ReadLine())
                {
                    Console.WriteLine($"{line}{shared}{line}");
                    Console.Write(shared + "\n");
                }
            }
        }

        static class Program
        {
            static int Main()
            {
                var work = new Work();
                string text = new string('-', 700);
                Threads.Run(6, in work, in text);
                return 0;
            }
        }
        """, string.Concat(Enumerable.Range(0, 500).Select(i => $"line {i} ü{(i % 3 == 0 ? "\r\n" : "\n")}")), lines: 1000);

    /// <summary>The whole process ends with the first error, and only that one is reported. What was written before stays.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Errors_on_several_threads_end_the_program_once(int level)
    {
        using var directory = new TempDirectory();
        string executable = Build(directory, """
            using System;
            using SafeSharp;

            struct Work : IWork<int[]>
            {
                public void Run(int thread, in int[] shared)
                {
                    string text = new string('x', thread + 1);
                    int sum = 0;
                    for (int i = 0; i <= shared.Length; i++)
                    {
                        sum += shared[i] / (thread % 2 == 0 ? 1 : shared[i]) + text.Length;
                    }

                    Console.WriteLine(sum);
                }
            }

            static class Program
            {
                static int Main()
                {
                    Console.WriteLine("before");
                    var shared = new int[] { 1, 2, 3 };
                    var work = new Work();
                    Threads.Run(8, in work, in shared);
                    Console.WriteLine("after");
                    return 0;
                }
            }
            """, level);
        for (int i = 0; i < Rounds; i++)
        {
            var result = NativeProgram.Execute(executable);
            Assert.Equal((LlvmEmitter.FailureStatus, "before\n", "safesharp: index out of range\n"), (result.ExitCode, result.StandardOutput.ReplaceLineEndings("\n"), FailurePlace.Remove(result.StandardError).ReplaceLineEndings("\n")));
        }
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void A_negative_number_of_threads_is_an_error_of_the_program(int level)
    {
        const string Source = """
            using System;
            using SafeSharp;
            struct Work : IWork<string> { public void Run(int thread, in string shared) { Console.WriteLine(shared); } }
            static class Program
            {
                static int Main()
                {
                    var work = new Work();
                    string text = "a";
                    Threads.Run(-1, in work, in text);
                    return 0;
                }
            }
            """;
        using var directory = new TempDirectory();
        var result = NativeProgram.Execute(Build(directory, Source, level));
        Assert.Equal((LlvmEmitter.FailureStatus, "", "safesharp: argument out of range"), (result.ExitCode, result.StandardOutput, FailurePlace.Remove(result.StandardError).Trim()));
    }

    /// <summary>A thread that uses up its stack ends the program in the same way as the first one, and never writes behind the stack.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void A_stack_overflow_on_another_thread_is_one_like_on_the_first(int level)
    {
        const string Source = """
            using System;
            using SafeSharp;
            struct Work : IWork<string>
            {
                static int Deep(int n)
                {
                    var items = new int[2];
                    items[n & 1] = 1;
                    int below = n == 0 ? 0 : Deep(n - 1);
                    return below + items[1];
                }
                public void Run(int thread, in string shared) { Console.WriteLine(Deep(thread == 1 ? -1 : 1000)); }
            }
            static class Program
            {
                static int Main()
                {
                    var work = new Work();
                    string text = "a";
                    START
                    return 0;
                }
            }
            """;
        using var directory = new TempDirectory();
        var first = NativeProgram.Execute(Build(directory, Source.Replace("START", "work.Run(1, in text);", StringComparison.Ordinal), level));
        var other = NativeProgram.Execute(Build(directory, Source.Replace("START", "Threads.Run(2, in work, in text);", StringComparison.Ordinal), level));
        Assert.NotEqual(0, first.ExitCode);
        Assert.Equal((first.ExitCode, first.StandardError), (other.ExitCode, other.StandardError));
    }

    /// <summary>Compares the lines without their order.</summary>
    private static void CompareLines(string source, string input, int lines)
    {
        using var directory = new TempDirectory();
        string assembly = directory.PathOf("program.dll");
        var compilation = ManagedOracle.Compile(directory.Write("Program.cs", source), assembly);
        Assert.True(compilation.Succeeded, compilation.AllOutput);
        var managed = ManagedOracle.Execute(assembly, input);
        Assert.Equal((0, ""), (managed.ExitCode, managed.StandardError));
        string[] expected = Sort(managed.StandardOutput);
        Assert.Equal(lines, expected.Length);
        foreach (int level in new[] { 0, 3 })
        {
            string executable = Build(directory, source, level);
            for (int i = 0; i < Rounds; i++)
            {
                var actual = NativeProgram.Execute(executable, input);
                Assert.Equal((0, ""), (actual.ExitCode, actual.StandardError));
                Assert.Equal(expected, Sort(actual.StandardOutput));
            }
        }

        static string[] Sort(string output) => [.. output.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal)];
    }

    private static string Build(TempDirectory directory, string source, int level)
    {
        string name = $"native{Guid.NewGuid():N}";
        return SafeSharpCli.Build(directory.Write($"{name}.cs", source), directory.PathOf(HostTarget.Executable(name)), level);
    }
}
