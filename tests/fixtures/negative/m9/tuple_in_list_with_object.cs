using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static void Main()
    {
        var pairs = new List<(Node, int)>();
        Console.WriteLine(pairs.Count);
    }
}
