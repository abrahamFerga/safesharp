using System;
using System.Collections.Generic;

static class Program
{
    static void Take(List<int> list) => list.Clear();

    static void Main()
    {
        List<int> list = [1];
        for (int i = 0; i < 3; i++)
        {
            if (i == 1)
            {
                Take(list);
                goto done;
            }
        }

    done:
        Console.WriteLine(list.Count);
    }
}
