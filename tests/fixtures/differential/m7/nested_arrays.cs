using System;
using System.Collections.Generic;

sealed class Item
{
    public int Id { get; }
    public int Value;

    public Item(int id)
    {
        Id = id;
        Value = id * 10;
    }
}

static class Program
{
    static int[]? Take(ref int[]? place)
    {
        int[]? taken = place;
        place = null;
        return taken;
    }

    static int Total(in List<int[]> arrays)
    {
        int total = 0;
        foreach (var array in arrays)
        {
            foreach (int value in array)
            {
                total += value;
            }

            total += array.Length * 1000;
        }

        return total;
    }

    static int Main()
    {
        var arrays = new List<int[]> { new int[2], new int[] { 1, 2, 3 } };
        arrays[0][1] = 5;
        arrays[1][0]++;
        Console.WriteLine(Total(in arrays));
        arrays[0] = new int[4];
        Console.WriteLine(Total(in arrays));

        var jagged = new int[]?[4];
        jagged[1] = new int[] { 4, 5 };
        jagged[2] = new int[1];
        jagged[2]![0] = 9;
        int sum = 0;
        foreach (var array in jagged)
        {
            if (array != null)
            {
                sum += array[0] * array.Length;
            }
        }

        Console.WriteLine(sum);
        jagged[2] = null;
        int[]? moved = Take(ref jagged[1]);
        if (moved != null && jagged[1] == null)
        {
            Console.WriteLine(moved[1]);
        }

        var cube = new int[]?[]?[2];
        cube[1] = new int[]?[3];
        cube[1]![2] = new int[] { 7, 8 };
        Console.WriteLine(cube[1]![2]![1]);

        var lists = new List<Item>?[3];
        lists[1] = new List<Item> { new Item(6) };
        lists[1]!.Add(new Item(7));
        lists[1]![0].Value++;
        Console.WriteLine(lists[1]![0].Value + lists[1]![1].Value);

        var boards = new Dictionary<int, Item?[]>();
        boards.Add(3, new Item?[3]);
        boards[3][2] = new Item(4);
        Console.WriteLine(boards[3][2]!.Value);
        return boards[3].Length;
    }
}
