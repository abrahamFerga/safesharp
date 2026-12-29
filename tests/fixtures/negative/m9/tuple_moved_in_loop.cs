using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static void Main()
    {
        var pair = (new Node(), 1);
        for (int i = 0; i < 2; i++)
        {
            var (node, count) = pair;
            Console.WriteLine(node.Value + count);
        }
    }
}
