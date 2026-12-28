using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static void Main()
    {
        var pair = (new Node(), 1);
        var (first, _) = pair;
        var (second, _) = pair;
        Console.WriteLine(first.Value + second.Value);
    }
}
