using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static void Main()
    {
        var a = new Node();
        a.Next = new Node();
        (a, a.Next!.Value) = (new Node(), 5);
        Console.WriteLine(a.Value);
    }
}
