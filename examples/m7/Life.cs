using System;
using System.Collections.Generic;

/// <summary>A cell of a grid without borders.</summary>
readonly struct Cell
{
    public readonly int X;
    public readonly int Y;

    public Cell(int x, int y)
    {
        X = x;
        Y = y;
    }
}

/// <summary>Conway's Game of Life. Only the living cells take up memory.</summary>
sealed class World
{
    private HashSet<Cell> _alive = new();

    public int Count => _alive.Count;

    public void Add(int x, int y)
    {
        _alive.Add(new Cell(x, y));
    }

    public void Advance()
    {
        var neighbors = new Dictionary<Cell, int>(_alive.Count * 4);
        foreach (var cell in _alive)
        {
            for (int y = cell.Y - 1; y <= cell.Y + 1; y++)
            {
                for (int x = cell.X - 1; x <= cell.X + 1; x++)
                {
                    var neighbor = new Cell(x, y);
                    if (x != cell.X || y != cell.Y)
                    {
                        neighbors[neighbor] = neighbors.TryGetValue(neighbor, out int count) ? count + 1 : 1;
                    }
                }
            }
        }

        var next = new HashSet<Cell>();
        foreach (var (cell, count) in neighbors)
        {
            if (count == 3 || (count == 2 && _alive.Contains(cell)))
            {
                next.Add(cell);
            }
        }

        _alive = next;
    }

    public void Print(int left, int top, int width, int height)
    {
        for (int y = top; y < top + height; y++)
        {
            for (int x = left; x < left + width; x++)
            {
                Console.Write(_alive.Contains(new Cell(x, y)) ? '#' : '.');
            }

            Console.WriteLine();
        }
    }

    /// <summary>The rows with living cells, sorted.</summary>
    public List<int> Rows()
    {
        var seen = new HashSet<int>();
        var rows = new List<int>();
        foreach (var cell in _alive)
        {
            if (seen.Add(cell.Y))
            {
                rows.Add(cell.Y);
            }
        }

        rows.Sort();
        return rows;
    }
}

static class Program
{
    static void Main()
    {
        // A glider moves by one cell in both directions every four generations.
        var glider = new World();
        glider.Add(1, 0);
        glider.Add(2, 1);
        glider.Add(0, 2);
        glider.Add(1, 2);
        glider.Add(2, 2);
        glider.Print(0, 0, 5, 5);
        for (int i = 0; i < 400; i++)
        {
            glider.Advance();
        }

        Console.WriteLine("The same glider, 100 cells further:");
        glider.Print(100, 100, 5, 5);

        // Five cells that need more than a thousand generations to settle.
        var pentomino = new World();
        pentomino.Add(1, 0);
        pentomino.Add(2, 0);
        pentomino.Add(0, 1);
        pentomino.Add(1, 1);
        pentomino.Add(1, 2);
        for (int generation = 1; generation <= 1200; generation++)
        {
            pentomino.Advance();
            if (generation % 200 == 0)
            {
                var rows = pentomino.Rows();
                Console.WriteLine($"Generation {generation}: {pentomino.Count} cells in {rows.Count} rows, from {rows[0]} to {rows[rows.Count - 1]}");
            }
        }
    }
}
