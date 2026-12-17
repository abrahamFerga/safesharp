using System;

sealed class List { public int[] Items = new int[2]; public int Count; public void Add(int x) { Items[Count] = x; Count++; } }

static class Program
{
    static int Main()
    {
        var list = new List();
        list.Add(1);
        list.Add(2);
        Console.Write("before ");
        list.Add(3);
        return 0;
    }
}
