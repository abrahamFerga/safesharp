using System;
using SafeSharp;

enum Color : byte { Red, Green, Blue }

struct Point { public int X; public double Y; public string? Name; }

struct Cell : IEquatable<Cell>
{
    public int Id;
    public Cell(int id) { Id = id; }

    public bool Equals(Cell other)
    {
        Console.Write($"{Id}?{other.Id} ");
        return Id == other.Id;
    }
}

static class Program
{
    static int Find<T>(ReadOnlySpan<T> all, T value) where T : unmanaged, IEquatable<T> => all.IndexOf(value);

    static void Main()
    {
        Span<Color> colors = [Color.Red, Color.Blue, Color.Green];
        Console.WriteLine($"{colors.IndexOf(Color.Green)} {colors.IndexOf((Color)9)} {colors.Contains(Color.Blue)} {colors.SequenceEqual(colors.Slice(0))} {colors.Slice(1).SequenceEqual(colors.Slice(0, 2))}");

        Point[] points = { new Point { X = 1, Y = double.NaN, Name = "a" }, new Point { X = 2, Y = 0.0, Name = "b" } };
        Span<Point> all = points;
        Console.WriteLine($"{all.IndexOf(new Point { X = 1, Y = double.NaN, Name = "a" })} {all.IndexOf(new Point { X = 2, Y = -0.0, Name = "b" })} {all.Contains(new Point { X = 2, Name = "c" })} {all.SequenceEqual(all.ToArray())}");

        Cell[] cells = { new Cell(1), new Cell(2), new Cell(3) };
        ReadOnlySpan<Cell> read = cells;
        Console.WriteLine(read.IndexOf(new Cell(2)));
        Console.WriteLine(read.Contains(new Cell(4)));
        Cell[] others = { new Cell(1), new Cell(2), new Cell(5) };
        Console.WriteLine(read.SequenceEqual(others));
        Console.WriteLine(read.Slice(1).SequenceEqual(read));
        Console.WriteLine(Find(read, new Cell(3)));
        Console.WriteLine(Find("abc", 'c'));
    }
}
