using System;
using System.Collections.Generic;

sealed class Box
{
    public string Name;
    public int[] Data;
    public Box? Next;

    public Box(string name, int size)
    {
        if (size < 0)
        {
            throw new ArgumentOutOfRangeException("size", "negative");
        }

        Name = name.Length > 0 ? name : throw new ArgumentException("empty", "name");
        Data = new int[size];
    }

    public Box Following => Next == null ? throw new InvalidOperationException("the end") : new Box(Next.Name, 1);

    public int First
    {
        get
        {
            if (Data.Length == 0)
            {
                throw new InvalidOperationException();
            }

            return Data[0];
        }

        set => Data[Data.Length > 0 ? 0 : throw new InvalidOperationException()] = value;
    }
}

struct Pair
{
    public Box? Left;
    public Box? Right;
}

static class Program
{
    static int Consume(Box box) => box.Data.Length;

    static int Join(Box a, string text, Box b) => a.Data.Length + text.Length + b.Data.Length;

    // The box moves only where nothing comes after it.
    static int Keep(Box box, bool isBad)
    {
        if (isBad)
        {
            Consume(box);
            throw new InvalidOperationException("consumed");
        }

        return Consume(box);
    }

    static void Split(ref Pair pair, out Box? left)
    {
        if (pair.Left == null)
        {
            throw new InvalidOperationException("no left");
        }

        left = pair.Left;
        pair.Left = null;
    }

    static int Length(string? text)
    {
        if (text == null)
        {
            throw new ArgumentNullException("text");
        }

        return text.Length;
    }

    static T Pick<T>(List<T> items, int index) where T : unmanaged =>
        index < items.Count ? items[index] : throw new ArgumentOutOfRangeException("index");

    static string Kind(int number)
    {
        switch (number)
        {
            case 0:
                return "zero";
            case 1:
                return "one";
            default:
                throw new NotSupportedException($"number {number}");
        }
    }

    static int Loop(int[] numbers)
    {
        int sum = 0;
        foreach (int number in numbers)
        {
            string text = "n" + number;
            sum += number > 100 ? throw new OverflowException(text) : text.Length;
            while (number < 0)
            {
                throw new ArgumentException(text);
            }
        }

        return sum;
    }

    static int Main()
    {
        var box = new Box("a", 3) { First = 5, Next = new Box("b", 2) };
        Console.WriteLine(box.First + box.Following.Data.Length);
        string? some = "text";
        Box? other = new Box("c", 4);
        Console.WriteLine(Join(new Box("d", 1), some ?? throw new ArgumentNullException("some"), other ?? throw new InvalidOperationException()));
        var pair = new Pair { Left = new Box("e", 6), Right = null };
        Split(ref pair, out Box? left);
        if (left == null)
        {
            throw new InvalidOperationException();
        }

        Console.WriteLine(left.Name + (pair.Left == null));
        Console.WriteLine(Length("four") + Pick(new List<int> { 7, 8 }, 1));
        Console.WriteLine(Kind(0) + Kind(1));
        Console.WriteLine(Loop(new[] { 1, 22, 100 }));
        return Keep(box, left.Data.Length == 0);
    }
}
