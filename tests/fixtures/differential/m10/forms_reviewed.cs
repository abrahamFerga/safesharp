using System;

// Structs that calculate their values in static readonly fields, patterns for elements and floating-point parts, and 'is string'.
struct Scaled(int size)
{
    public int Double = size * 2;

    public int Next { get; } = size + 1;
}

struct Pair
{
    public const int Limit = 9;
    public Scaled Part = new Scaled(3);
    public int Value;

    public Pair(int value)
    {
        Value = value > 2 ? Limit : -value;
    }
}

struct Box<T> where T : unmanaged
{
    public T Content;
    public int Count = 2;

    public Box(T content)
    {
        Content = content;
    }
}

static class Table
{
    public static readonly int Size = Other.Sum + 1;
    public static readonly Scaled First = new Scaled(Size);
    public static readonly Pair Small = new Pair(1);
    public static readonly Pair Large = new Pair(5);
    public static readonly Box<int> Boxed = new Box<int>(Large.Value);
}

static class Other
{
    public static readonly int Base = 4;
    public static readonly int Sum = Base + Last.Value;
}

static class Last
{
    public static readonly int Value = 7;
}

sealed class Node
{
    public int Value;
    public double Weight;
    public Node? Next;
}

static class Program
{
    static int Say(int value)
    {
        Console.WriteLine($"say {value}");
        return value;
    }

    static int Kind(Node node) => node switch
    {
        { Weight: var weight } when weight > 1.5 => 1,
        { Weight: double weight } when weight < 0 => 2,
        { Weight: _ } => 3,
    };

    static int Nodes(Node?[] nodes) => nodes switch
    {
        [{ Value: 1, Next: { Value: var next } }, .., null] => next,
        [Node, _] => 50,
        [not null, ..] => 70,
        _ => -1,
    };

    static int Texts(string?[] texts) => texts is [{ Length: 1 }, "b", string last] ? last.Length : 0;

    static double Ends(double[] values) => values is [var first, .., var last] ? first + last : 0;

    static bool IsText(string? text) => text is string;

    static void Main()
    {
        Console.WriteLine($"{Table.First.Double} {Table.First.Next} {Table.Small.Value} {Table.Large.Value} {Table.Large.Part.Double}");
        Console.WriteLine(Table.Boxed.Content * Table.Boxed.Count);
        Console.WriteLine($"{Kind(new Node { Weight = 2 })} {Kind(new Node { Weight = -1 })} {Kind(new Node())}");
        Console.WriteLine(Nodes([new Node { Value = 1, Next = new Node { Value = 9 } }, new Node(), null]));
        Console.WriteLine($"{Nodes([new Node(), new Node()])} {Nodes([new Node(), null])} {Nodes([null])} {Nodes([])}");
        Console.WriteLine($"{Texts(["a", "b", "cc"])} {Texts(["a", "b", null])} {Ends([1.5, 2, 3]) == 4.5} {IsText("")} {IsText(null)}");
        int[] numbers = [1, 2, 3];
        int i = 1;
        Console.WriteLine(numbers[^(i = 2)] + numbers[^i]);
        numbers[^Say(1)] += Say(5);
        Console.WriteLine(numbers[2]);
    }
}
