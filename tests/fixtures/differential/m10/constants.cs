using System;
using System.Collections.Generic;

// Static readonly fields: only calculated values, also of structs, of other types and in several threads.
enum Color
{
    Red,
    Green,
}

readonly struct Point
{
    public readonly int X;
    public readonly int Y;

    public Point(int x, int y)
    {
        X = x;
        Y = y;
    }

    public static readonly Point Origin = new Point(0, 0);
    public static readonly Point Unit = new Point(1, Limits.Big % 10 + Origin.X);

    public int Sum() => X + Y;
}

struct Entry
{
    public string? Name;
    public int Value;
}

static class Limits
{
    public const int Big = 1_007;
    public static readonly int Small = 5;
    public static readonly int Twice = Small * 2 + Big;
    public static readonly long Wide = (long)int.MaxValue + Small;
    public static readonly double Half = 0.5 * Small;
    public static readonly string Name = "limits";
    public static readonly string Nothing = string.Empty;
    public static readonly bool IsBig = Twice > 100 && Small != 0;
    public static readonly Color Favorite = IsBig ? Color.Green : Color.Red;
    public static readonly Entry First = new Entry { Name = "first", Value = Small };
    internal static readonly char Letter = 'q';
    private static readonly int Hidden = -Small;

    public static int Get() => Hidden + Small;
}

sealed class Work
{
    public static readonly int Factor = 3;
}

static class Program
{
    private static readonly string Greeting = "hello";

    static string Greet(string who) => Greeting + " " + who;

    static void Main()
    {
        Console.WriteLine(Limits.Small + Limits.Twice);
        Console.WriteLine(Limits.Wide);
        Console.WriteLine(Limits.Half == 2.5);
        Console.WriteLine(Limits.Name.Length + Limits.Name);
        Console.WriteLine(Limits.Favorite == Color.Green);
        Console.WriteLine(Limits.First.Name + Limits.First.Value);
        Console.WriteLine(Limits.Letter);
        Console.WriteLine(Limits.Get());
        Console.WriteLine(Point.Unit.Sum());
        Console.WriteLine(Point.Unit.X + Point.Origin.Y);
        var copy = Limits.First;
        copy.Name = "changed";
        copy.Value++;
        Console.WriteLine(copy.Name + Limits.First.Name + Limits.First.Value);
        Console.WriteLine(Greet("you"));
        for (int i = 0; i < Limits.Small; i++)
        {
            if (i == Work.Factor)
            {
                Console.WriteLine(i);
            }
        }

        string kept = Limits.Name;
        kept += "!";
        Console.WriteLine(kept + Limits.Name + Limits.Nothing.Length);
    }
}
