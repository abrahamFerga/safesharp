using System;
using System.Collections.Generic;

static class Program
{
    static void Show(in Dictionary<ulong, int> map)
    {
        foreach (var (key, value) in map)
        {
            Console.Write($"{key}:{value} ");
        }

        foreach (ulong key in map.Keys)
        {
            if (key == 4)
            {
                continue;
            }

            if (key == 6)
            {
                break;
            }

            Console.Write($"{key} ");
        }

        Console.WriteLine(map.Count);
    }

    static void Main()
    {
        // A new key takes the place that was freed last.
        var map = new Dictionary<ulong, int>(2);
        for (ulong i = 1; i < 8; i++)
        {
            map.Add(i, (int)i * 10);
        }

        Show(in map);
        map.Remove(2);
        map.Remove(5);
        map.Remove(3);
        map[100] = 1;
        map[200] = 2;
        Show(in map);
        map[4] = 3;
        map[300] = 4;
        map[400] = 5;
        Show(in map);
        map.Remove(1);
        map.Remove(400);
        Show(in map);
        map.Clear();
        map[9] = 6;
        map[8] = 7;
        Show(in map);
        map.Remove(9);
        map.Remove(8);
        Show(in map);
        map[7] = 8;
        map[6] = 9;
        Show(in map);

        // Keys that differ only in their upper bits.
        var sparse = new HashSet<ulong>();
        for (ulong i = 0; i < 3000; i++)
        {
            sparse.Add(i << 44);
            sparse.Remove((i / 3) << 44);
        }

        ulong sum = 0;
        foreach (ulong key in sparse)
        {
            sum = sum * 31 + (key >> 44);
        }

        Console.WriteLine($"{sparse.Count} {sum}");
    }
}
