using System;
using System.Collections.Generic;

static class Program
{
    static bool Has<T>(in List<T> list, T item)
        where T : unmanaged => list.Contains(item);

    static void Main()
    {
        var list = new List<int> { 1 };
        Console.Write(Has(in list, 1));
    }
}
