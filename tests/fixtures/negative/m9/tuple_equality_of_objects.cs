using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static void Main()
    {
        var a = (new Node(), 1);
        var b = (new Node(), 1);
        Console.WriteLine(a == b);
    }
}
