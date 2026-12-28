using System;

enum Color : byte
{
    Red,
    Green,
    Blue,
}

struct Point
{
    public int X;
    public string? Name;
}

sealed class Grid
{
    private readonly int[] _cells = { 5, 3, 9, 1 };

    public void Sort() => Array.Sort(_cells);

    public int Find(int value) => Array.IndexOf(_cells, value);

    public void Shift() => Array.Copy(_cells, 0, _cells, 1, _cells.Length - 1);

    public void Read(ref int[] into) => Array.Copy(_cells, into, 2);

    public void Show() => Program.Show(in _cells);
}

static class Program
{
    public static void Show(in int[] numbers)
    {
        foreach (int n in numbers)
        {
            Console.Write($"{n} ");
        }

        Console.WriteLine();
    }

    static void SortAll<T>(ref T[] items, T filler)
        where T : unmanaged
    {
        Array.Reverse(items);
        Array.Fill(items, filler);
    }

    static int[] Create(int n)
    {
        var numbers = new int[n];
        uint state = 7;
        for (int i = 0; i < n; i++)
        {
            state = state * 1103515245 + 12345;
            numbers[i] = (int)(state >> 16) % 50 - 25;
        }

        return numbers;
    }

    static void Main()
    {
        for (int n = 0; n < 40; n += 3)
        {
            int[] numbers = Create(n);
            Array.Sort(numbers);
            Show(in numbers);
        }

        var grid = new Grid();
        grid.Sort();
        grid.Show();
        Console.WriteLine($"{grid.Find(9)} {grid.Find(4)}");
        grid.Shift();
        grid.Show();
        var two = new int[3];
        grid.Read(ref two);
        Show(in two);

        int[] a = { 1, 2, 3, 4, 5 };
        Array.Copy(a, 1, a, 0, 4);
        Show(in a);
        Array.Copy(a, 0, a, 2, 3);
        Show(in a);
        Array.Copy(a, a, 5);
        int[] b = new int[5];
        Array.Copy(a, 1, b, 2, 0);
        Array.Copy(a, b, a.Length);
        Array.Reverse(b);
        Show(in b);
        Array.Fill(b, b[1] + b.Length);
        Show(in b);
        Array.Clear(b);
        Show(in b);
        Console.WriteLine($"{Array.IndexOf(a, 3)} {Array.LastIndexOf(a, 3)} {Array.IndexOf(b, 7)} {Array.IndexOf(Create(5), 99)}");
        SortAll(ref b, 8);
        Show(in b);

        Color[] colors = { Color.Blue, Color.Red, Color.Green };
        Array.Sort(colors);
        Console.WriteLine($"{(int)colors[0]}{(int)colors[1]}{(int)colors[2]} {Array.IndexOf(colors, Color.Blue)}");
        bool[] flags = { true, false, true };
        Array.Sort(flags);
        Console.WriteLine($"{flags[0]} {flags[1]} {flags[2]}");
        ulong[] large = { ulong.MaxValue, 1, 1UL << 63 };
        Array.Sort(large);
        Console.WriteLine($"{large[0]} {large[1]} {large[2]}");
        double[] doubles = { 1.5, double.NaN, -0.0 };
        Console.WriteLine($"{Array.IndexOf(doubles, double.NaN)} {Array.IndexOf(doubles, 0.0)}");

        string[] words = { "pear" + a[0], "Apple", "apple", "", "zoo" };
        Array.Sort(words);
        Console.WriteLine(string.Join("|", words));
        Console.WriteLine($"{Array.IndexOf(words, "apple")} {Array.LastIndexOf(words, "nothing")}");
        Array.Reverse(words);
        string[] copy = { "", "", "", "", "" };
        Array.Copy(words, 0, copy, 1, 4);
        Array.Fill(words, copy[1] + "!");
        Console.WriteLine(string.Join("|", copy) + string.Join("|", words));
        string?[] slots = { "b" + a[0], null, "a" };
        Array.Sort(slots);
        Console.WriteLine($"{slots[0]}|{slots[1]}|{slots[2]} {Array.IndexOf(slots, null)}");
        Array.Clear(slots);
        Console.WriteLine(slots[2] == null);

        Point[] points = { new Point { X = 1, Name = "p" + a[0] }, new Point { X = 2 } };
        Console.WriteLine($"{Array.IndexOf(points, new Point { X = 2 })} {Array.IndexOf(points, points[0])}");
        Array.Reverse(points);
        Console.WriteLine(points[1].Name);
    }
}
