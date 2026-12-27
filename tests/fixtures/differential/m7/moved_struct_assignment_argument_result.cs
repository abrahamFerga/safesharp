using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Parsed
{
    public Node? Root;
    public string? Error;
    public int Position;

    public Parsed(Node? root, string? error, int position) { Root = root; Error = error; Position = position; }

    public readonly bool IsGood => Error == null;

    public readonly int Sum() => (Root == null ? -100 : Root.Value) + Position;

    public static Parsed operator +(Parsed left, Parsed right) => new Parsed(left.Root, right.Error, left.Position + right.Position);
}

// All of its fields can only be assigned in the constructor. It moves like any other struct with an object.
readonly struct Fixed
{
    public Fixed(Node? node, int count) { Node = node; Count = count; }
    public Node? Node { get; }
    public readonly int Count;
    public int Sum() => (Node == null ? 0 : Node.Value) + Count;
}

struct Named<T> where T : unmanaged
{
    public Node? Node;
    public T Value;
}

static class Program
{
    static Parsed Parse(int i)
    {
        if (i % 3 == 0) { return new Parsed(null, "error " + i, i); }
        var parsed = new Parsed(new Node(i * 10), null, i);
        return parsed;
    }

    static Parsed Same(Parsed parsed) => parsed;

    static Parsed Marked(Parsed parsed, string mark) { parsed.Error = mark; return parsed; }

    static Node? RootOf(Parsed parsed) => parsed.Root;

    static int Use(Parsed parsed) => parsed.Sum();

    static int UseBoth(Parsed first, int between, Parsed second) => first.Sum() * 1000 + between * 100 + second.Sum();

    static Fixed Fix(int i) => new Fixed(i == 0 ? null : new Node(i), i + 1);

    static int Main()
    {
        int total = 0;
        for (int i = 0; i < 5; i++)
        {
            var parsed = Parse(i);
            Console.WriteLine($"{parsed.IsGood} {parsed.Sum()} {parsed.Error}");
            var moved = parsed;
            var again = Marked(Same(moved), "mark " + i);
            Console.WriteLine($"{again.IsGood} {again.Sum()} {again.Error}");
            total += Use(again);
        }

        // Nobody takes these results.
        Parse(1);
        Same(Parse(2));
        _ = Parse(4);

        Console.WriteLine(UseBoth(Parse(1), Use(Parse(2)), Same(Parse(4))));
        Parsed a = Parse(7);
        Parsed b;
        b = a;
        a = Parse(8);
        Console.WriteLine($"{a.Sum()} {b.Sum()}");
        b = a;
        Console.WriteLine(b.Sum());

        var sum = b + Parse(3);
        sum = sum + Parse(5);
        Console.WriteLine($"{sum.Sum()} {sum.Error ?? "none"}");
        var root = RootOf(sum);
        Console.WriteLine(root == null ? "none" : $"{root.Value}");

        var f = Fix(3);
        var g = f;
        f = Fix(0);
        Console.WriteLine($"{f.Sum()} {g.Sum()} {g.Count}");
        f = g;
        Console.WriteLine(f.Sum());

        var named = new Named<long> { Node = new Node(4), Value = 5_000_000_000 };
        var other = named;
        named = new Named<long>();
        Console.WriteLine($"{other.Node!.Value} {other.Value} {named.Node == null} {named.Value}");
        return (total + 1000) % 100;
    }
}
