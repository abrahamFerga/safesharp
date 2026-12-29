using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

struct Slot
{
    public Node? Node;
    public int Count;
}

static class Program
{
    static void Main()
    {
        var a = new Slot { Count = 2 };
        var b = a with { Count = 3 };
        Console.WriteLine(a.Count + b.Count);
    }
}
