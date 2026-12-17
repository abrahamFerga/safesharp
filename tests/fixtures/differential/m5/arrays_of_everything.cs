using System;

struct Item { public byte Small; public double Big; public char Letter; public Inner Inner; }
struct Inner { public short A; public long B; }
enum Mode : short { Off, On = -5 }

sealed class Grid
{
    private readonly bool[] _cells;
    public int Width { get; }
    public Grid(int width, int height) { Width = width; _cells = new bool[width * height]; }
    public bool this[int x, int y] { get => _cells[y * Width + x]; set => _cells[y * Width + x] = value; }
    public int Neighbours(int x, int y)
    {
        int n = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int a = x + dx, b = y + dy;
                if ((dx != 0 || dy != 0) && a >= 0 && a < Width && b >= 0 && b < _cells.Length / Width && this[a, b]) n++;
            }
        }

        return n;
    }
}

static class Program
{
    static Grid Step(in Grid grid, int height)
    {
        var next = new Grid(grid.Width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < grid.Width; x++)
            {
                int n = grid.Neighbours(x, y);
                next[x, y] = n == 3 || (n == 2 && grid[x, y]);
            }
        }

        return next;
    }

    static int Main()
    {
        var items = new Item[3];
        items[1].Small = 255;
        items[1].Small++;
        items[2] = new Item { Small = 7, Big = 2.5, Letter = 'q', Inner = new() { A = -3, B = long.MaxValue } };
        items[0].Inner.B = items[2].Inner.B - 1;
        items[1] = items[2];
        items[2].Inner.A--;
        foreach (var item in items) Console.WriteLine($"{item.Small} {(int)(item.Big * 2)} {(int)item.Letter} {item.Inner.A} {item.Inner.B}");

        bool[] flags = { true, false, true };
        char[] letters = { 'o', 'k' };
        double[] reals = new[] { 0.5, 1, 2 };
        var modes = new Mode[] { Mode.On, Mode.Off };
        ulong[] wide = new ulong[2] { ulong.MaxValue, 1 };
        int trues = 0;
        foreach (bool flag in flags) if (flag) trues++;
        double total = 0;
        foreach (var real in reals) total += real;
        Console.WriteLine($"{trues} {letters[0]}{letters[1]} {(int)(total * 10)} {(int)modes[0]} {wide[0] + wide[1]}");
        Console.WriteLine(new int[0].Length);
        Console.WriteLine(new[] { 3, 4, 5 }[1]);

        var grid = new Grid(5, 5);
        grid[1, 2] = grid[2, 2] = grid[3, 2] = true;
        for (int i = 0; i < 3; i++) grid = Step(in grid, 5);
        for (int y = 0; y < 5; y++)
        {
            for (int x = 0; x < 5; x++) Console.Write(grid[x, y] ? '#' : '.');
            Console.WriteLine();
        }

        return 0;
    }
}
