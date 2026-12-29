using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

record struct Link(Node? Target);

static class Program
{
    static void Main()
    {
        Console.WriteLine(new Link(null) == new Link(null));
    }
}
