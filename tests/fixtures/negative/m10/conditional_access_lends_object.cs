using System;
using System.Diagnostics.Contracts;

sealed class Node(int value)
{
    public int Value = value;
    public Node? Next;
}

static class Program
{

    static void Main()
    {
        Node? node = new Node(1);
        Node? next = node?.Next;
        Console.WriteLine(next == null);
    }
}
