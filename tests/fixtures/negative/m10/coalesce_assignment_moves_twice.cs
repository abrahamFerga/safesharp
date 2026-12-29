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
        Node? first = null;
        Node? second = null;
        Node node = new Node(1);
        first ??= node;
        second ??= node;
        Console.WriteLine(first.Value + second.Value);
    }
}
