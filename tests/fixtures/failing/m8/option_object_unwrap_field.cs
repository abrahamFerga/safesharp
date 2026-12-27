using System;
using System.Collections.Generic;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next = null) { Value = value; Next = next; }
}

sealed class Slot
{
    private Option<Node> _content = new Some<Node>(new Node(1));

    public Node Take()
    {
        Node node = _content.Unwrap();
        _content = new None();
        return node;
    }
}

static class Program
{
    static void Main()
    {
        var slot = new Slot();
        var taken = new List<Node>();
        for (int i = 0; i < 3; i++)
        {
            Console.WriteLine(i);
            taken.Add(slot.Take());
        }
    }
}
