using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node? Next; }

static class Program
{
    static void Main()
    {
        int[]?[] array = new int[]?[2];
        var node = new Node();
        int index = 2;
        Console.WriteLine("before");
        (node.Value, array[Say(index)]) = (Say(1), new int[Say(3)]);
        Console.WriteLine(node.Value);
    }

    static int Say(int value)
    {
        Console.WriteLine(value);
        return value;
    }
}
