using System;
using System.Collections.Generic;

sealed class Circle
{
    public int Radius;
}

struct Rect
{
    public int Width;
    public int Height;
}

struct Empty
{
}

union Shape(Circle, Rect, Empty);

union Number(int, char);

static class Program
{
    static bool Say(string text, bool result)
    {
        Console.Write($"[{text}]");
        return result;
    }

    static bool IsLarge(in Circle circle) => circle.Radius > 10;

    static string Kind(int number, int limit) => number switch
    {
        < 0 when Say("negative", limit < 0) => "both negative",
        < 0 => "negative",
        0 or 1 when Say("small", limit == 7) => "small seven",
        _ when number > limit => "over",
        1 => "one",
        var other when other == limit => "same",
        _ => "other",
    };

    static int Area(in Shape shape) => shape switch
    {
        Circle circle when IsLarge(in circle) => 1000,
        Circle circle when circle.Radius == 0 => 0,
        Circle circle => circle.Radius * circle.Radius * 3,
        Rect rect when rect.Width == rect.Height => rect.Width * rect.Width,
        Rect { Width: 0 } or Rect { Height: 0 } => -1,
        Rect { Width: var width, Height: > 1 and var height } => width * height,
        Rect rect => rect.Width,
        Empty => 7,
    };

    static void Statement(ref Shape shape)
    {
        switch (shape)
        {
            case Circle circle when circle.Radius < 3:
                circle.Radius += 10;
                break;
            case Circle { Radius: 11 or 12 } circle:
                circle.Radius = 1;
                break;
            default:
                Console.Write("default ");
                break;
            case Empty when Say("empty", true):
                shape = new Rect { Width = 3 };
                break;
        }
    }

    static string Text(string? text, bool condition)
    {
        switch (text)
        {
            case null when condition:
                return "null and condition";
            case "a" when condition:
            case "b" when !condition:
                return "ab";
            case { Length: > 3 and < 6 }:
                return "4 or 5";
            case ['x', .., 'z']:
                return "x to z";
            case null:
                return "null";
            case var other when other.Length == 0:
                return "empty";
            default:
                return text;
        }
    }

    static void Main()
    {
        foreach (int number in new int[] { -5, 0, 1, 3, 4, 9 })
        {
            Console.WriteLine($"{number}: {Kind(number, 3)} {Kind(number, 7)} {Kind(number, -9)}");
        }

        Shape shape = new Circle { Radius = 2 };
        Console.WriteLine(Area(in shape));
        for (int i = 0; i < 4; i++)
        {
            Statement(ref shape);
            Console.WriteLine(Area(in shape));
        }

        shape = new Circle { Radius = 0 };
        Console.WriteLine(Area(in shape));
        shape = new Rect { Width = 4, Height = 4 };
        Console.WriteLine(Area(in shape));
        shape = new Rect { Width = 4, Height = 5 };
        Console.WriteLine(Area(in shape));
        shape = new Rect { Width = 4, Height = 1 };
        Console.WriteLine(Area(in shape));
        shape = new Rect { Width = 4 };
        Console.WriteLine(Area(in shape));
        shape = new Empty();
        Statement(ref shape);
        Console.WriteLine(Area(in shape));

        foreach (string? text in new string?[] { null, "a", "b", "xyz", "xz", "x", "", "four", "sixsix", "xabcdez" })
        {
            Console.WriteLine($"{Text(text, true)}, {Text(text, false)}");
        }

        Number unit = 'c';
        Console.WriteLine(unit switch { int value when value > 1 => 1, char and char => 2, _ => 3 });
    }
}
