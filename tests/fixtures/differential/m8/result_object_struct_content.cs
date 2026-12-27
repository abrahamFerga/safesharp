using System;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next = null) { Value = value; Next = next; }
    public void Raise() { Value++; }
    public int Sum() => Next == null ? Value : Value + Next.Sum();
}

struct Pair
{
    public Node? Left;
    public int Count;
    public string? Name;
    public Pair(int count) { Left = new Node(count); Count = count; Name = $"p{count}"; }
    public void Bump() { Count++; }
    public readonly int Sum() => Count + (Left == null ? 0 : Left.Sum());
}

// Has no object, so it is copied like on .NET.
struct Point
{
    public int X;
    public Point(int x) { X = x; }
    public void Move() { X++; }
}

static class Program
{
    static Result<Pair, int> Make(int count) => count < 0 ? new Err<int>(count) : new Ok<Pair>(new Pair(count));

    static void Main()
    {
        Pair pair = Make(3).Unwrap();
        pair.Bump();
        Console.WriteLine($"{pair.Count} {pair.Left!.Value} {pair.Name} {pair.Sum()}");

        var result = Make(4);
        if (result is Ok<Pair> ok)
        {
            ok.Value.Left!.Raise();
            Console.WriteLine($"{ok.Value.Count} {ok.Value.Left!.Value} {ok.Value.Name} {ok.Value.Sum()}");
        }

        // Takes the object out of the struct out of the result.
        if (result is Ok<Pair> again)
        {
            Node? left = again.Value.Left;
            Console.WriteLine(left == null ? 0 : left.Value);
        }

        Console.WriteLine($"{Make(-1).IsErr} {Make(-7).UnwrapErr()}");
        Result<int, Pair> failed = new Err<Pair>(new Pair(6));
        Console.WriteLine(failed.UnwrapErr().Sum());
        Make(8).Unwrap().Bump();

        Result<Point, Node> point = new Ok<Point>(new Point(1));
        if (point is Ok<Point> here)
        {
            here.Value.Move(); // Moves a copy.
            Console.WriteLine(here.Value.X);
        }

        Point copy = point.Unwrap();
        copy.Move();
        point.Unwrap().Move();
        Console.WriteLine($"{copy.X} {point.Unwrap().X}");
    }
}
