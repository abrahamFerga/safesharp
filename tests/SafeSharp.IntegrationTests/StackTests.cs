using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>Recursion uses the stack of the operating system, which ends a program that needs more, see ADR-0010.</summary>
public class StackTests
{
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

    /// <summary>Builds structures of END objects without recursion and frees them in different ways.</summary>
    private const string Deep = """
        using System;
        sealed class Tree { public int Value; public int[]? Items; public Tree? Left; public Link? Links; public Tree? Right; public Tree?[]? Kids; }
        sealed class Link { public Tree? Down; public Link? Next; public Leaf Leaf = new Leaf(); }
        sealed class Leaf { public int Value; }
        static class Program
        {
            static Tree? Build(int count, int shape)
            {
                Tree? root = null;
                Append(ref root, count, shape);
                return root;
            }

            static void Append(ref Tree? end, int count, int shape)
            {
                for (int i = 0; i < count; i++)
                {
                    end = new Tree { Value = i & 1 };
                    if (shape == 4 && i % 3 == 0) end.Items = new int[1];
                    if (shape == 0 || (shape == 2 && i % 2 == 0)) { end = ref end.Left; }
                    else if (shape == 3)
                    {
                        // The way to the next tree leads through an object of another class.
                        end.Links = new Link { Next = new Link() };
                        end = ref end.Links.Next!.Down;
                    }
                    else if (shape == 5)
                    {
                        // The way to the next tree leads through an element of an array of trees, see ADR-0026.
                        end.Kids = new Tree?[2];
                        end.Kids[0] = new Tree();
                        end = ref end.Kids[1];
                    }
                    else { end.Left = new Tree(); end = ref end.Right; }
                }
            }

            static int Use(Tree? tree) => tree == null ? 0 : tree.Value + 1;

            static int Main()
            {
                int sum = 0;
                for (int shape = 0; shape < 6; shape++)
                {
                    var tree = Build(END, shape);
                    if (shape == 1) tree = null;
                    if (shape == 2) { tree!.Left = null; }
                    if (shape == 3) sum += Use(tree);
                    else sum += tree == null ? 100 : 1;
                    Console.WriteLine(sum);
                }

                return 7;
            }
        }
        """;

    /// <summary>
    /// Builds chains of END nodes, in which each node owns the next one through collections and arrays, see ADR-0021. A node is
    /// complete before it moves into the next one, because no reference can walk through an indexer.
    /// </summary>
    private const string DeepCollections = """
        using System;
        using System.Collections.Generic;
        sealed class Node
        {
            public int Value;
            public List<Node>? Children;
            public Dictionary<int, Node>? Map;
            public Queue<Job>? Jobs;
            public Stack<List<Node>>? Groups;
            public Node?[]?[]? Grid;
            public List<Node?[]>? Rows;
        }

        sealed class Job { public Node? Node; public List<int> Numbers = new List<int>(); }

        static class Program
        {
            static Node Build(int count, int shape)
            {
                var inner = new Node();
                for (int i = 0; i < count; i++)
                {
                    var outer = new Node { Value = i & 1 };
                    if (shape == 0) { outer.Children = new List<Node> { inner }; }
                    else if (shape == 1) { outer.Map = new Dictionary<int, Node> { { i, inner } }; }
                    else if (shape == 2)
                    {
                        outer.Jobs = new Queue<Job>();
                        outer.Jobs.Enqueue(new Job());
                        outer.Jobs.Enqueue(new Job { Node = inner });
                    }
                    else if (shape == 3)
                    {
                        outer.Groups = new Stack<List<Node>>();
                        outer.Groups.Push(new List<Node> { new Node(), inner });
                        outer.Groups.Push(new List<Node>());
                    }
                    else if (shape == 4)
                    {
                        outer.Grid = new Node?[]?[2];
                        outer.Grid[1] = new Node?[] { null, inner };
                    }
                    else { outer.Rows = new List<Node?[]> { new Node?[1], new Node?[] { inner } }; }
                    inner = outer;
                }

                return inner;
            }

            static int Main()
            {
                for (int shape = 0; shape < 6; shape++)
                {
                    var node = Build(END, shape);
                    Console.WriteLine(node.Value + shape);
                    if (shape == 0) { node.Children!.Clear(); }
                    if (shape == 1) { Console.WriteLine(node.Map!.Remove(END - 1)); }
                    if (shape == 2) { while (node.Jobs!.TryDequeue(out _)) { } }
                    if (shape == 4) { node.Grid![1] = null; }
                }

                return 7;
            }
        }
        """;

    /// <summary>Freeing needs no stack, whatever the shape is. There is room for about a hundred bytes per object here.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Frees_structures_of_any_depth(int level)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", Deep.Replace("END", "1000000", StringComparison.Ordinal));
        string executable = SafeSharpCli.Build(source, directory.PathOf("p.exe"), level);

        var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit);

        Assert.Equal((7, "1\r\n101\r\n102\r\n103\r\n104\r\n105\r\n".Replace("\r\n", HostTarget.LineEnd, StringComparison.Ordinal), "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
    }

    /// <summary>The classes of the library belong to the cycle of classes, too.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Frees_collections_of_any_depth(int level)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", DeepCollections.Replace("END", "1000000", StringComparison.Ordinal));
        string executable = SafeSharpCli.Build(source, directory.PathOf("p.exe"), level);

        var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit);

        Assert.Equal((7, "1\r\n2\r\nTrue\r\n3\r\n4\r\n5\r\n6\r\n".Replace("\r\n", HostTarget.LineEnd, StringComparison.Ordinal), "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
    }

    [Theory]
    [InlineData(Deep)]
    [InlineData(DeepCollections)]
    public void Frees_every_object_of_deep_structures(string program)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", program.Replace("END", "300", StringComparison.Ordinal));

        var result = DifferentialResult.Run(source);
        var run = CheckedHeap.Run(source, OptimizationLevel.O3);

        Assert.StartsWith("exit 7,", result.Managed);
        Assert.Equal(new DifferentialResult(result.Managed, result.Managed, result.Managed), result);
        Assert.Equal(result.Managed, $"exit {run.Process.ExitCode}, output '{run.Process.StandardOutput}'");
        Assert.True(run.Allocated > 1500 && run.Allocated == run.Freed, $"{run.Allocated} allocated, {run.Freed} freed");
    }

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

        var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit);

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

        var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit);

        Assert.Equal((HostTarget.StackExhaustion, $"start{HostTarget.LineEnd}", "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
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

        var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit);

        Assert.Equal((HostTarget.StackExhaustion, "", "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
    }
}
