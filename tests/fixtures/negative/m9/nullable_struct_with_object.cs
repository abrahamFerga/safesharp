using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static void Main()
    {
        (Node, int)? pair = (new Node(), 1);
        Console.WriteLine(pair == null);
    }
}
