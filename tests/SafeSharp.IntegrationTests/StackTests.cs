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

    /// <summary>
    /// The way to the next object always leads through an interface, see ADR-0051. Each shape is another place in which
    /// an object can own the next one.
    /// </summary>
    private const string DeepInterfaces = """
        using System;
        using System.Collections.Generic;
        interface INode { int Value(); }
        interface IOther { int Value(); }
        sealed class Leaf : INode, IOther { public int Value() => 9; }
        sealed class One : INode { public string Name = "one"; public INode Next; public One(INode next) { Next = next; } public int Value() => 1; }
        sealed class Two : INode { public INode? Next; public Leaf? Leaf; public INode? Right; public int Value() => 2; }
        sealed class Many : INode, IOther
        {
            public List<INode>? Items;
            public Dictionary<int, INode>? Map;
            public INode?[]? Array;
            public INode?[]?[]? Grid;
            public Pair Pair;
            public IOther? Other;
            public Many? Same;
            public int Value() => 3;
        }

        struct Pair { public int Number; public INode? Node; public string? Text; }

        static class Program
        {
            static INode Build(int count, int shape)
            {
                INode inner = new Leaf();
                for (int i = 0; i < count; i++)
                {
                    if (shape == 0) { inner = new One(inner); continue; }
                    if (shape == 1) { inner = new Two { Next = new Leaf(), Leaf = new Leaf(), Right = inner }; continue; }
                    var outer = new Many();
                    if (shape == 2) { outer.Items = new List<INode> { new Leaf(), inner, new Two() }; }
                    else if (shape == 3) { outer.Map = new Dictionary<int, INode> { { i, inner } }; }
                    else if (shape == 4) { outer.Array = new INode?[] { null, inner }; }
                    else if (shape == 5) { outer.Grid = new INode?[]?[2]; outer.Grid[1] = new INode?[] { inner, null }; }
                    else if (shape == 6) { outer.Pair.Node = inner; outer.Pair.Text = "text" + (i & 7); }
                    else { outer.Other = new Many { Same = new Many { Pair = new Pair { Node = inner } } }; }
                    inner = outer;
                }

                return inner;
            }

            static int Main()
            {
                for (int shape = 0; shape < 8; shape++)
                {
                    INode node = Build(END, shape);
                    Console.WriteLine(node.Value() + shape * 10);
                    if (shape == 1) { node = new Leaf(); }
                    if (node is Many many) { many.Array = null; if (many.Items != null) { many.Items.Clear(); } }
                }

                return 7;
            }
        }
        """;

    /// <summary>
    /// Builds chains of END nodes in which each node has a share of the next one in a struct, and the structs are elements, see ADR-0054.
    /// This is how a program writes a graph.
    /// </summary>
    private const string DeepStructs = """
        using System;
        using System.Collections.Generic;
        using SafeSharp;
        interface INode { }
        sealed class Hidden : INode { public Shared<INode>? Shared; public Shared<Node>? Back; public Shared<INode>?[]? All; }
        struct Edge { public Shared<Node>? To; public int Weight; public Shared<INode>? Behind; }
        struct Pair { public Edge First; public string? Name; public Edge Second; }
        struct Block { public Edge[]? Edges; public int Count; }
        sealed class Node
        {
            public int Value;
            public Edge[]? Edges;
            public List<Edge>? List;
            public Queue<Edge>? Queue;
            public Stack<Pair>? Stack;
            public Dictionary<int, Edge>? Map;
            public Edge[]?[]? Grid;
            public List<Pair[]>? Rows;
            public Block Block;
            public SortedDictionary<int, Edge>? Sorted;
            public SortedSet<Key>? Set;
            public PriorityQueue<Edge, Key>? Waiting;
            public Dictionary<Key, int>? Keys;
        }

        struct Key : IComparable<Key>, IEquatable<Key>
        {
            public Shared<Node>? Of;
            public int Number;
            public int CompareTo(Key other) => Number.CompareTo(other.Number);
            public bool Equals(Key other) => Number == other.Number && Of == other.Of;
            public override bool Equals(object? other) => other is Key key && Equals(key);
            public override int GetHashCode() => Number;
        }

        static class Program
        {
            static Shared<Node> Build(int count, int shape)
            {
                var inner = new Shared<Node>(new Node());
                for (int i = 0; i < count; i++)
                {
                    var outer = new Node { Value = i & 1 };
                    var edge = new Edge { To = inner, Weight = i };
                    if (shape == 0) { outer.Edges = new Edge[] { default, edge, edge }; }
                    else if (shape == 1) { outer.List = new List<Edge> { edge }; }
                    else if (shape == 2) { outer.Queue = new Queue<Edge>(); outer.Queue.Enqueue(edge); }
                    else if (shape == 3) { outer.Stack = new Stack<Pair>(); outer.Stack.Push(new Pair { Second = edge, Name = "n" }); }
                    else if (shape == 4) { outer.Map = new Dictionary<int, Edge> { { i, edge } }; }
                    else if (shape == 5) { outer.Grid = new Edge[]?[] { null, new Edge[] { edge } }; }
                    else if (shape == 6) { outer.Rows = new List<Pair[]> { new Pair[1], new Pair[] { new Pair { First = edge } } }; }
                    else if (shape == 7) { outer.Block = new Block { Edges = new Edge[] { edge }, Count = 1 }; }
                    else if (shape == 9) { outer.Sorted = new SortedDictionary<int, Edge> { { i, edge }, { -1, default } }; }
                    else if (shape == 10) { outer.Set = new SortedSet<Key> { new Key { Of = inner, Number = i } }; }
                    else if (shape == 11) { outer.Waiting = new PriorityQueue<Edge, Key>(); outer.Waiting.Enqueue(edge, new Key { Of = inner }); }
                    else if (shape == 12) { outer.Keys = new Dictionary<Key, int> { { new Key { Of = inner }, i } }; }
                    else
                    {
                        // Through an interface, a share of it, and an array of such shares, see ADR-0051.
                        var last = new Shared<INode>(new Hidden { Back = inner });
                        var middle = new Shared<INode>(new Hidden { All = new Shared<INode>?[] { null, last } });
                        outer.List = new List<Edge> { new Edge { Behind = new Shared<INode>(new Hidden { Shared = middle }) } };
                    }

                    inner = new Shared<Node>(outer);
                }

                return inner;
            }

            static int Main()
            {
                for (int shape = 0; shape < 13; shape++)
                {
                    Shared<Node>? node = Build(END, shape);
                    Console.WriteLine(node.Value.Value + shape);
                    if (shape == 1)
                    {
                        // The last owner is an element of a list in a variable.
                        var last = new List<Edge> { new Edge { To = node } };
                        node = null;
                        last.Clear();
                        Console.WriteLine(last.Count);
                    }
                    else if (shape == 2)
                    {
                        // Here it is an element of an array that is freed as a whole.
                        var last = new Edge[2];
                        last[1].To = node;
                        node = null;
                        last = new Edge[1];
                        Console.WriteLine(last[0].To == null);
                    }
                }

                return 7;
            }
        }
        """;

    private const string DeepRecursiveStructs = """
        using System;
        using System.Collections.Generic;
        using SafeSharp;
        struct A { public Shared<A>? X; public int N; }
        struct B { public Shared<List<B>>? X; public int N; }
        struct C { public Shared<C[]>? X; public int N; }
        struct D { public Shared<Dictionary<string, D>>? X; public int N; }
        struct E { public Shared<Locked<E>>? X; public int N; }
        struct F { public Shared<Channel<F>>? X; public int N; }
        struct G { public Shared<Shared<G>>? X; public int N; }
        struct H { public I In; public int N; }
        struct I { public Shared<H>? X; }
        struct J { public (Shared<J>? X, int N) T; }
        // Both threads go down the same chain and let go of it. Whichever is last at an object frees it, and all that only this object keeps.
        sealed class Job : IJob
        {
            private A _chain;
            private readonly Shared<Channel<int>> _done;
            public Job(A chain, Shared<Channel<int>> done) { _chain = chain; _done = done; }
            public void Run()
            {
                int n = 0;
                while (_chain.X != null) { _chain = _chain.X.Value; n++; if (n == END / 2) { _chain = default; } }
                _done.Value.Send(n);
            }
        }
        static class Program
        {
            static int Main()
            {
                var a = new A(); for (int i = 0; i < END; i++) { a = new A { X = new Shared<A>(a), N = i }; }
                Console.WriteLine(a.N); a = default;
                var b = new B(); for (int i = 0; i < END; i++) { b = new B { X = new Shared<List<B>>(new List<B> { default, b }), N = i }; }
                Console.WriteLine(b.N); b = default;
                var c = new C(); for (int i = 0; i < END; i++) { c = new C { X = new Shared<C[]>(new C[] { c, c }), N = i }; }
                Console.WriteLine(c.N); c = default;
                var d = new D(); for (int i = 0; i < END; i++) { d = new D { X = new Shared<Dictionary<string, D>>(new Dictionary<string, D> { { "k", d } }), N = i }; }
                Console.WriteLine(d.N); d = default;
                var e = new E(); for (int i = 0; i < END; i++) { e = new E { X = new Shared<Locked<E>>(new Locked<E>(e)), N = i }; }
                Console.WriteLine(e.N); e = default;
                var f = new F(); for (int i = 0; i < END; i++) { var q = new Channel<F>(1); q.Send(f); f = new F { X = new Shared<Channel<F>>(q), N = i }; }
                Console.WriteLine(f.N); f = default;
                var g = new G(); for (int i = 0; i < END; i++) { g = new G { X = new Shared<Shared<G>>(new Shared<G>(g)), N = i }; }
                Console.WriteLine(g.N); g = default;
                var h = new H(); for (int i = 0; i < END; i++) { h = new H { In = new I { X = new Shared<H>(h) }, N = i }; }
                Console.WriteLine(h.N); h = default;
                var j = new J(); for (int i = 0; i < END; i++) { j = new J { T = (new Shared<J>(j), i) }; }
                Console.WriteLine(j.T.N); j = default;
                var done = new Shared<Channel<int>>(new Channel<int>(2));
                for (int i = 0; i < END; i++) { a = new A { X = new Shared<A>(a), N = i }; }
                using (var first = Threads.Start(new Job(a, done)))
                using (var second = Threads.Start(new Job(a, done)))
                {
                    a = default;
                    done.Value.Receive(out int one);
                    done.Value.Receive(out int two);
                    Console.WriteLine(one + two);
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
    [MemberData(nameof(Levels))]
    public void Frees_objects_behind_interfaces_of_any_depth(int level)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", DeepInterfaces.Replace("END", "1000000", StringComparison.Ordinal));
        string executable = SafeSharpCli.Build(source, directory.PathOf("p.exe"), level);

        var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit);

        string output = string.Concat(new[] { 1, 12, 23, 33, 43, 53, 63, 73 }.Select(n => $"{n}{HostTarget.LineEnd}"));
        Assert.Equal((7, output, "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
    }

    /// <summary>
    /// The structs with the shares are elements of arrays and collections. There are 13 chains, and with 1,000,000 levels each
    /// the program needs 18 seconds, too close to the time limit on a busy computer. 300,000 levels are enough: a call for
    /// each level would need at least 32 bytes of stack for each, and there are 8 MB on Linux and less on Windows.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Frees_shared_objects_in_structs_of_any_depth(int level)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", DeepStructs.Replace("END", "300000", StringComparison.Ordinal));
        string executable = SafeSharpCli.Build(source, directory.PathOf("p.exe"), level);

        var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit);

        Assert.Equal((7, "1\r\n2\r\n0\r\n3\r\nTrue\r\n4\r\n5\r\n6\r\n7\r\n8\r\n9\r\n10\r\n11\r\n12\r\n13\r\n".Replace("\r\n", HostTarget.LineEnd, StringComparison.Ordinal), "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
    }

    /// <summary>The structs have a share of something that has the same struct. At the end, two threads free one chain.</summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Frees_structs_with_shares_of_themselves_of_any_depth(int level)
    {
        using var directory = new TempDirectory();
        string source = directory.Write("p.cs", DeepRecursiveStructs.Replace("END", "1000000", StringComparison.Ordinal));
        string executable = SafeSharpCli.Build(source, directory.PathOf("p.exe"), level);

        var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit);

        string output = string.Concat(Enumerable.Repeat($"999999{HostTarget.LineEnd}", 9)) + $"1000000{HostTarget.LineEnd}";
        Assert.Equal((7, output, "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
    }

    [Theory]
    [InlineData(Deep)]
    [InlineData(DeepRecursiveStructs)]
    [InlineData(DeepCollections)]
    [InlineData(DeepStructs)]
    [InlineData(DeepInterfaces)]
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
    public void Unlimited_recursion_ends_the_program(int level) =>
        AssertRunsOutOfStack(Recursive.Replace("END", "-1", StringComparison.Ordinal), level, $"start{HostTarget.LineEnd}");

    /// <summary>
    /// With LLVM 19.1.0, these numbers of fields give 4,032 bytes from call to call at level 0 and 4,016 at level 3. Such a
    /// frame has no stack probe and leaves the least stack at the overflow, see ADR-0010.
    /// </summary>
    public static TheoryData<int, int> FramesJustUnderOnePage => new() { { 0, 86 }, { 3, 460 } };

    [Theory]
    [MemberData(nameof(FramesJustUnderOnePage))]
    public void Unlimited_recursion_with_frames_just_under_one_page_ends_the_program(int level, int fields) =>
        AssertRunsOutOfStack(WithFields(fields), level);

    /// <summary>
    /// A frame of more than one page could skip the guard page, if nothing touched its pages in order. LLVM turns simpler
    /// recursions into loops, which then never end.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Unlimited_recursion_with_large_frames_ends_the_program(int level) =>
        AssertRunsOutOfStack($$"""
            struct Huge { public long {{Fields(1000)}}; }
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
            """, level);

    /// <summary>
    /// Four structs of 8,000 bytes are in memory at both levels, so a frame is larger than all that Windows keeps for the
    /// overflow. It must not skip that either.
    /// </summary>
    [Theory]
    [MemberData(nameof(Levels))]
    public void Unlimited_recursion_with_frames_larger_than_the_kept_stack_ends_the_program(int level) =>
        AssertRunsOutOfStack($$"""
            struct Huge { public long {{Fields(1000)}}; }
            static class Program
            {
                static long Deep(int n, ref Huge a, ref Huge b, ref Huge c, ref Huge d)
                {
                    if (n == -5) return a.F0 + b.F1 + c.F2 + d.F3;
                    Huge e = b, f = c, g = d, h = a;
                    e.F0 += n;
                    return Deep(n + 1, ref e, ref f, ref g, ref h) + h.F999;
                }

                static int Main()
                {
                    Huge a = default, b = default, c = default, d = default;
                    return (int)Deep(0, ref a, ref b, ref c, ref d);
                }
            }
            """, level);

    /// <summary>
    /// ADR-0010: Windows handles the overflow on what is left of the stack, and with too little the program ends with an
    /// access violation instead. How much that needs depends on the machine and on how the program was started, so this
    /// measures what is left. Nothing crashes: the program ends itself at the overflow.
    /// </summary>
    [Theory]
    [MemberData(nameof(FramesJustUnderOnePage))]
    public void Windows_keeps_stack_for_handling_the_overflow(int level, int fields)
    {
        HostTarget.RequireWindows("Linux needs no stack to end a program whose stack is full");
        using var directory = new TempDirectory();
        string module = CheckedHeap.EmitModule(directory.Write("p.cs", WithFields(fields)));
        string executable = directory.PathOf("p.exe");
        module = module.Replace("define i32 @main()", "define internal i32 @program()", StringComparison.Ordinal) + EndAtOverflow;
        CheckedHeap.Build(module, level == 0 ? OptimizationLevel.O0 : OptimizationLevel.O3, executable);

        var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit);

        Assert.True(run.ExitCode > 20 * 1024, $"The status is {run.ExitCode}. It should be the bytes left at the overflow, more than 20,480, see ADR-0010.");
    }

    /// <summary>
    /// Ends the program at its first exception. The status is then the space between the stack pointer and the lowest page
    /// of the stack, which no program can use, or 1 if the exception is not a stack overflow.
    /// </summary>
    private const string EndAtOverflow = """

        declare ptr @AddVectoredExceptionHandler(i32, ptr)
        declare void @GetCurrentThreadStackLimits(ptr, ptr)
        declare i32 @TerminateProcess(ptr, i32)

        ; EXCEPTION_POINTERS: the record, which starts with the code, and the context, with the stack pointer at 152.
        define internal i32 @measure(ptr %exception) {
          %low_slot = alloca i64
          %high_slot = alloca i64
          call void @GetCurrentThreadStackLimits(ptr %low_slot, ptr %high_slot)
          %low = load i64, ptr %low_slot
          %record = load ptr, ptr %exception
          %code = load i32, ptr %record
          %context_slot = getelementptr i8, ptr %exception, i64 8
          %context = load ptr, ptr %context_slot
          %pointer_slot = getelementptr i8, ptr %context, i64 152
          %pointer = load i64, ptr %pointer_slot
          %usable = add i64 %low, 4096
          %wide_left = sub i64 %pointer, %usable
          %left = trunc i64 %wide_left to i32
          %overflow = icmp eq i32 %code, u0xC00000FD
          %status = select i1 %overflow, i32 %left, i32 1
          %ended = call i32 @TerminateProcess(ptr inttoptr (i64 -1 to ptr), i32 %status)
          ret i32 0
        }

        define i32 @main() {
          %handler = call ptr @AddVectoredExceptionHandler(i32 1, ptr @measure)
          %status = call i32 @program()
          ret i32 %status
        }
        """;

    private static string Fields(int count) => string.Join(", ", Enumerable.Range(0, count).Select(i => $"F{i}"));

    /// <summary>A recursion whose frame grows with the number of fields. It can write, as most functions of real programs can.</summary>
    private static string WithFields(int count) => $$"""
        struct Frame { public long {{Fields(count)}}; }
        static class Program
        {
            static long Deep(int n, Frame frame)
            {
                if (n == -5) System.Console.WriteLine(n);
                frame.F{{count - 1}} += n;
                long below = Deep(n + 1, frame);
                return below * 3 + frame.F{{count - 1}} + frame.F0;
            }

            static int Main() => (int)Deep(0, default);
        }
        """;

    private static void AssertRunsOutOfStack(string program, int level, string output = "")
    {
        using var directory = new TempDirectory();
        string executable = SafeSharpCli.Build(directory.Write("p.cs", program), directory.PathOf("p.exe"), level);

        var run = NativeProgram.Run(executable, [], NativeProgram.TimeLimit);

        Assert.Equal((HostTarget.StackExhaustion, output, "", false), (run.ExitCode, run.StandardOutput, run.StandardError, run.TimedOut));
    }
}
