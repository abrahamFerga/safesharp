using System;
using System.Collections;
using System.Collections.Generic;

internal sealed class Node
{
    public int Value;
    public Node? Next;
}

internal sealed class Chain
{
    private Node? _first = new Node { Value = 1, Next = new Node { Value = 2 } };
    public IEnumerable<int> Values()
    {
        var node = _first;
        while (node != null)
        {
            yield return node.Value;
            node = node.Next;
        }
    }
}

internal static class Program
{
    private static void Main()
    {
        foreach (int value in new Chain().Values())
        {
            Console.WriteLine(value);
        }
    }
}
