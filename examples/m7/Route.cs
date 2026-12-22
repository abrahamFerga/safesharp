using System;
using System.Collections.Generic;

namespace Route;

// Reads a map and finds a shortest way from S to E with a breadth-first search. Going up or down a step of the ground
// (the digits) by more than one is not possible, and '#' is a wall.
internal static class Program
{
    private static int Main()
    {
        var map = Map.Read();
        int start = map.Find('S');
        int end = map.Find('E');
        if (start < 0 || end < 0)
        {
            Console.WriteLine("The map needs an S and an E.");
            return 2;
        }

        var route = Search(in map, start, end, out int visited);
        if (route == null)
        {
            Console.WriteLine($"There is no way. {visited} places can be reached.");
            return 1;
        }

        Console.WriteLine($"{route.Count - 1} steps, {visited} places visited");
        map.Draw(in route);
        Describe(in map, in route);
        return 0;
    }

    private static List<int>? Search(in Map map, int start, int end, out int visited)
    {
        var previous = new int[map.Size];
        for (int i = 0; i < previous.Length; i++)
        {
            previous[i] = -1;
        }

        var next = new Queue<int>();
        next.Enqueue(start);
        previous[start] = start;
        visited = 0;
        while (next.TryDequeue(out int place))
        {
            visited++;
            if (place == end)
            {
                var route = new List<int> { end };
                while (place != start)
                {
                    place = previous[place];
                    route.Add(place);
                }

                route.Reverse();
                return route;
            }

            for (int i = 0; i < 4; i++)
            {
                int neighbor = map.Neighbor(place, (Direction)i);
                if (neighbor >= 0 && previous[neighbor] < 0 && map.CanStep(place, neighbor))
                {
                    previous[neighbor] = place;
                    next.Enqueue(neighbor);
                }
            }
        }

        return null;
    }

    // The directions, with equal ones in a row as one leg.
    private static void Describe(in Map map, in List<int> route)
    {
        var legs = new Stack<Leg>();
        for (int i = 1; i < route.Count; i++)
        {
            var direction = map.DirectionOf(route[i - 1], route[i]);
            if (legs.TryPeek(out var last) && last.Direction == direction)
            {
                legs.Pop();
                legs.Push(new Leg(direction, last.Length + 1));
            }
            else
            {
                legs.Push(new Leg(direction, 1));
            }
        }

        // A stack gives its last element first, so this is the way back.
        Console.Write("Way back:");
        foreach (var leg in legs)
        {
            Console.Write($" {Map.LetterOf(Map.Opposite(leg.Direction))}{leg.Length}");
        }

        Console.WriteLine();
    }
}

internal enum Direction
{
    North,
    East,
    South,
    West,
}

internal readonly struct Leg
{
    public readonly Direction Direction;
    public readonly int Length;

    public Leg(Direction direction, int length)
    {
        Direction = direction;
        Length = length;
    }
}

internal sealed class Map
{
    private const char Wall = '#';

    // All lines, filled up to the same width.
    private readonly List<char> _places = new();
    private int _width;

    public int Size => _places.Count;

    public static Map Read()
    {
        var lines = new List<char>();
        var lengths = new List<int>();
        int length = 0;
        int width = 0;
        int c;
        while ((c = Console.Read()) >= 0)
        {
            if (c == '\n')
            {
                lengths.Add(length);
                length = 0;
            }
            else if (c != '\r')
            {
                lines.Add((char)c);
                length++;
                width = Math.Max(width, length);
            }
        }

        if (length > 0)
        {
            lengths.Add(length);
        }

        var map = new Map { _width = width };
        map._places.EnsureCapacity(width * lengths.Count);
        int start = 0;
        foreach (int count in lengths)
        {
            for (int x = 0; x < width; x++)
            {
                map._places.Add(x < count ? lines[start + x] : Wall);
            }

            start += count;
        }

        return map;
    }

    public int Find(char wanted)
    {
        int place = 0;
        foreach (char c in _places)
        {
            if (c == wanted)
            {
                return place;
            }

            place++;
        }

        return -1;
    }

    public int Neighbor(int place, Direction direction)
    {
        int x = place % _width;
        switch (direction)
        {
            case Direction.North:
                return place - _width;
            case Direction.East:
                return x == _width - 1 ? -1 : place + 1;
            case Direction.South:
                return place + _width < _places.Count ? place + _width : -1;
            default:
                return x == 0 ? -1 : place - 1;
        }
    }

    public bool CanStep(int from, int to) => _places[to] != Wall && Math.Abs(HeightOf(to) - HeightOf(from)) <= 1;

    public Direction DirectionOf(int from, int to)
    {
        int difference = to - from;
        return difference == 1 ? Direction.East : difference == -1 ? Direction.West : difference > 0 ? Direction.South : Direction.North;
    }

    public static Direction Opposite(Direction direction) => (Direction)(((int)direction + 2) % 4);

    public static char LetterOf(Direction direction) => "NESW"[(int)direction];

    public void Draw(in List<int> route)
    {
        var drawing = new List<char>(_places.Count);
        foreach (char c in _places)
        {
            drawing.Add(c == '0' ? ' ' : c);
        }

        for (int i = 1; i < route.Count - 1; i++)
        {
            drawing[route[i]] = '*';
        }

        for (int i = 0; i < drawing.Count; i++)
        {
            Console.Write(drawing[i]);
            if (i % _width == _width - 1)
            {
                Console.WriteLine();
            }
        }
    }

    private int HeightOf(int place)
    {
        char c = _places[place];
        return c >= '0' && c <= '9' ? c - '0' : 0;
    }
}
