using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static void Main()
    {
        var pair = (new Node(), 1);
        var other = pair;
        Console.WriteLine(pair.Item2 + other.Item2);
    }
}
