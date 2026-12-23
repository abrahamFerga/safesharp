using System;
using System.Collections.Generic;

static class Program
{
    static int Sum(in List<List<int>> rows)
    {
        int sum = 0;
        foreach (var row in rows)
        {
            foreach (int value in row)
            {
                sum += value;
            }
        }

        return sum;
    }

    static List<List<int>> Triangle(int size)
    {
        var rows = new List<List<int>>();
        for (int i = 0; i < size; i++)
        {
            var row = new List<int>();
            for (int k = 0; k <= i; k++)
            {
                row.Add(k == 0 || k == i ? 1 : rows[i - 1][k - 1] + rows[i - 1][k]);
            }

            rows.Add(row);
        }

        return rows;
    }

    static int Main()
    {
        var rows = Triangle(6);
        Console.WriteLine(Sum(in rows));
        rows[1].Add(100);
        rows[2][0] = 7;
        rows[3][1] += 4;
        Console.WriteLine(Sum(in rows));
        foreach (var row in rows)
        {
            row.RemoveAt(0);
        }

        Console.WriteLine(Sum(in rows));
        rows[0] = new List<int> { 1, 2, 3 };
        rows.RemoveAt(4);
        rows.Insert(1, new List<int> { 50 });
        rows.Reverse();
        foreach (var row in rows)
        {
            Console.WriteLine(row.Count);
        }

        rows.Clear();
        rows.Add(new List<int>());
        return rows.Count * 10 + rows[0].Count;
    }
}
