using System;
using System.Collections.Generic;

// Positions from the end and ranges of strings: what is evaluated when, and the limits.
sealed class Box(int value)
{
    public int Value = value;
}

struct Point
{
    public int X;
    public int Y;
}

static class Program
{
    static int Say(string text, int value)
    {
        Console.WriteLine(text);
        return value;
    }

    static int Grow(ref List<int> list)
    {
        list.Add(99);
        return 1;
    }

    static int[] Make()
    {
        Console.WriteLine("array");
        return new int[] { 1, 2, 3 };
    }

    static string Name(string name)
    {
        Console.WriteLine("text");
        return name + "!";
    }

    static string Middle(string text, int from, int to) => text[from..to];

    static void Main()
    {
        int[] numbers = { 10, 20, 30, 40 };
        Console.WriteLine(numbers[^1]);
        Console.WriteLine(numbers[^4]);
        numbers[^2] = 5;
        numbers[^2] += 7;
        numbers[^1]++;
        Console.WriteLine($"{numbers[2]} {numbers[3]}");
        for (int i = 1; i <= numbers.Length; i++)
        {
            Console.Write(numbers[^i]);
            Console.Write(' ');
        }

        Console.WriteLine();
        Console.WriteLine(Make()[^Say("index", 2)]);

        var points = new Point[2];
        points[^1].X = 3;
        points[^1].Y = points[^1].X + 1;
        Console.WriteLine(points[1].X + points[1].Y);
        ref int y = ref points[^1].Y;
        y = 50;
        Console.WriteLine(points[1].Y);

        var boxes = new Box?[] { new Box(1), new Box(2) };
        Console.WriteLine(boxes[^1]!.Value);
        boxes[^2] = new Box(7);
        Console.WriteLine(boxes[0]!.Value);

        var list = new List<int>();
        list.Add(1);
        list.Add(2);
        Console.WriteLine(list[^1]);
        list[^1] = 8;
        list[^2] += 4;
        Console.WriteLine($"{list[0]} {list[1]}");
        Console.WriteLine(list[^Grow(ref list)]); // The length counts what the index added.

        var owned = new List<Box>();
        owned.Add(new Box(3));
        owned.Add(new Box(4));
        owned[^1].Value += 10;
        Console.WriteLine(owned[^1].Value);
        owned[^2] = new Box(6);
        Console.WriteLine(owned[0].Value);

        string text = "héllo wörld";
        Console.WriteLine(text[^1]);
        Console.WriteLine(text[1..3]);
        Console.WriteLine(text[..5]);
        Console.WriteLine(text[6..]);
        Console.WriteLine(text[..]);
        Console.WriteLine(text[^5..]);
        Console.WriteLine(text[2..^2]);
        Console.WriteLine(text[^4..^1]);
        Console.WriteLine(text[3..3].Length);
        Console.WriteLine(text[text.Length..].Length);
        Console.WriteLine(text[^0..].Length);
        Console.WriteLine(""[..].Length);
        Console.WriteLine(Name("abc")[Say("from", 1)..^Say("to", 1)]);
        Console.WriteLine(Middle(text, 0, 1) + Middle(text, 10, 11));
        text = text[1..] + text[0..1];
        Console.WriteLine(text);
        string part = text[..2];
        text = "gone";
        Console.WriteLine(part + text[^1]);
    }
}
