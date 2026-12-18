using System;
using System.Collections.Generic;

enum Color
{
    Red = -1,
    Green,
    Blue,
}

struct Empty
{
}

struct Position
{
    public int X;
    public short Y;
    public bool IsUsed;

    public Position(int x, int y)
    {
        X = x;
        Y = (short)y;
        IsUsed = y > 0;
    }

    public int Move()
    {
        X++;
        return X;
    }
}

struct Cell
{
    public Position Position;
    public Color Color;
}

sealed class Index
{
    public Dictionary<int, Position>? Positions;
    private Dictionary<Position, int> _numbers = new();

    public int Count => _numbers.Count;

    public int NumberOf(Position position)
    {
        if (!_numbers.TryGetValue(position, out int number))
        {
            number = _numbers.Count + 1;
            _numbers.Add(position, number);
        }

        return number;
    }
}

static class Program
{
    static int CountOf<T>(in Dictionary<int, T> map, int limit)
        where T : unmanaged
    {
        int count = 0;
        foreach (var (key, _) in map)
        {
            if (key < limit)
            {
                count++;
            }
        }

        return count;
    }

    static T Largest<T>(in Dictionary<int, T> map, T result)
        where T : unmanaged
    {
        int largest = int.MinValue;
        foreach (KeyValuePair<int, T> pair in map)
        {
            if (pair.Key > largest)
            {
                largest = pair.Key;
                result = pair.Value;
            }
        }

        return result;
    }

    static void Main()
    {
        var ages = new Dictionary<int, long> { { 5, 50 }, { 3, 30 } };
        ages[7] = 70;
        ages[5] += 1;
        ages[5]++;
        ages.Add(-1, -10);
        Console.WriteLine($"{ages.Count} {ages[5]} {ages.ContainsKey(3)} {ages.ContainsKey(4)} {ages.TryAdd(3, 1)} {ages.TryAdd(4, 40)}");
        Console.WriteLine($"{ages.Remove(3)} {ages.Remove(3)} {ages.Remove(5, out long five)} {five} {ages.Remove(6, out long six)} {six}");
        Console.WriteLine($"{ages.TryGetValue(7, out long seven)} {seven} {ages.TryGetValue(8, out long eight)} {eight}");
        Console.WriteLine($"{CountOf(in ages, 5)} {Largest(in ages, 0)}");

        var cells = new HashSet<Cell>();
        for (int i = 0; i < 40; i++)
        {
            cells.Add(new Cell { Position = new Position(i % 3, i % 4 - 1), Color = (Color)(i % 2 - 1) });
        }

        Console.Write(cells.Count);
        foreach (var cell in cells)
        {
            Console.Write($" {cell.Position.X},{cell.Position.Y},{(int)cell.Color}");
        }

        Console.WriteLine($" {cells.Contains(default)}");

        var colors = new Dictionary<Color, Position> { [Color.Blue] = new Position(1, 2), [Color.Red] = new Position(3, 4), [Color.Blue] = new Position(5, 6) };
        foreach (var (color, position) in colors)
        {
            Console.Write($"{(int)color} {position.Move()} {position.X} ");
        }

        foreach (var pair in colors)
        {
            Console.Write($"{pair.Value.Move()} {pair.Value.X} ");
        }

        Console.WriteLine(colors[Color.Blue].X);
        var flags = new Dictionary<bool, char> { [true] = 'x' };
        var single = new HashSet<Empty> { new Empty(), default };
        Console.WriteLine($"{flags.ContainsKey(false)} {flags[true]} {single.Count}");

        var index = new Index { Positions = new() { [2] = new Position(8, 9) } };
        Console.WriteLine($"{index.NumberOf(new Position(1, 1))} {index.NumberOf(new Position(1, 2))} {index.NumberOf(new Position(1, 1))} {index.Count}");
        var last = new Position();
        foreach (var position in index.Positions!.Values)
        {
            last = position;
        }

        Console.WriteLine(index.NumberOf(last));

        var pairs = new Queue<KeyValuePair<int, char>>();
        pairs.Enqueue(new KeyValuePair<int, char>(1, 'a'));
        Console.WriteLine($"{pairs.Peek().Key}{pairs.Peek().Value} {pairs.Contains(new(1, 'a'))} {pairs.Contains(new(1, 'b'))} {pairs.Contains(default)}");
    }
}
