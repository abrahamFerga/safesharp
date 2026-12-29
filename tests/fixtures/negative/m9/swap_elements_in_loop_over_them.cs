using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static void Main()
    {
        var list = new List<Node> { new Node(), new Node() };
        foreach (var node in list)
        {
            (list[0], list[1]) = (list[1], list[0]);
        }
    }
}
