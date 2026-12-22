using System;
using System.Collections.Generic;

static class Program
{
    static int Count<T>()
        where T : unmanaged
    {
        var set = new HashSet<T>();
        return set.Count;
    }

    static void Main()
    {
        Console.Write(Count<int>());
    }
}
