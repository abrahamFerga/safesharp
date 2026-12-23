using System;
using System.Collections.Generic;

static class Program
{
    static int RemoveLast(ref List<int> list)
    {
        int last = list[list.Count - 1];
        list.RemoveAt(list.Count - 1);
        return last;
    }

    static int Main()
    {
        var list = new List<int> { 7, 8, 9 };
        list[0] = RemoveLast(ref list);
        list[1] += RemoveLast(ref list);
        Console.WriteLine(list[0]);
        return 0;
    }
}
