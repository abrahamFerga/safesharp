using System;

struct Point { public int X; }

sealed class Bag
{
    public int[] Items = { 4, 5, 6 };
    public string Name = "bag";
}

static class Program
{
    static int[] Make(int length) { Console.Write("make "); return new int[length]; }

    static int Main()
    {
        foreach (int x in Make(2)) Console.Write(x);
        Console.WriteLine();
        foreach (int x in new int[0]) Console.Write(x);
        var bag = new Bag();
        foreach (int item in bag.Items) Console.Write($"{item} ");
        foreach (char c in bag.Name) Console.Write(c);
        foreach (var c in "") Console.Write(c);
        Console.WriteLine();
        string text = "abc";
        foreach (char c in text) { text = "changed"; Console.Write(c); }
        Console.WriteLine(text);
        var points = new Point[2];
        foreach (Point p in points) { var q = p; q.X = 5; Console.Write(q.X + p.X); }
        Console.WriteLine(points[0].X);
        int outer = 0;
        foreach (int a in bag.Items)
        {
            foreach (int b in bag.Items)
            {
                if (b == 5) continue;
                if (a == 6) break;
                outer = outer * 10 + a + b - 8;
            }
        }

        return outer % 1000;
    }
}
