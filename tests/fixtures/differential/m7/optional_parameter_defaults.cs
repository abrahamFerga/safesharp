using System;
using System.Collections.Generic;

struct Point
{
    public int X;
    public int Y;
    public Point(int x, int y) { X = x; Y = y; }
}

sealed class Leaf
{
    public int Value;
    public Leaf(int value) { Value = value; }
}

sealed class Holder<T>
{
    public T? Value;
    public int Count;

    public Holder(T? value = default, Point start = default)
    {
        Count = (value == null ? 1 : 10) + start.X;
        Value = value;
    }
}

sealed class Grid
{
    public int Sum;

    public int this[int index, Point offset = default]
    {
        get { return index + offset.X + Sum; }
        set { Sum = value + offset.X; }
    }
}

static class Program
{
    static int Known<T>(T? value = default) => value == null ? 1 : 2;
    static T? Same<T>(T? value = default) => value;
    static T? Nothing<T>() => Same<T>();
    static int Add(int number, Point point = default) => number + point.X * 10 + point.Y;
    static int AddNew(int number, Point point = new Point()) => number + point.X * 10 + point.Y;
    static int Key(int number, KeyValuePair<int, bool> pair = default) => pair.Value ? number + pair.Key : number;

    static int Main()
    {
        // The default of T? is null for an object, and zero for a value, which is not null.
        Console.WriteLine($"{Known<Leaf>()} {Known<Leaf>(new Leaf(1))} {Known<int>()} {Known<int>(5)}");
        Console.WriteLine($"{Nothing<int>()} {(Nothing<Leaf>() == null ? 1 : 0)} {Nothing<Point>().Y}");
        Console.WriteLine($"{Add(1)} {Add(1, new Point(2, 3))} {AddNew(1)} {AddNew(1, new Point(2, 3))} {Key(1)} {Key(1, new KeyValuePair<int, bool>(2, true))}");

        var empty = new Holder<Leaf>();
        var full = new Holder<Leaf>(new Leaf(7));
        var number = new Holder<int>(start: new Point(4, 0));
        Console.WriteLine($"{empty.Count} {full.Count} {number.Count} {number.Value}");

        var grid = new Grid();
        grid[1] += 4;
        grid[1]++;
        grid[1, new Point(2, 0)] = grid[2];
        return grid[1];
    }
}
