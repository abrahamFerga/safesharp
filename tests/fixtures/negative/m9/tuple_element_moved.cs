using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static void Main()
    {
        var pair = (new Node(), 1);
        var node = pair.Item1;
        Console.WriteLine(pair.Item1.Value + node.Value);
    }
}
