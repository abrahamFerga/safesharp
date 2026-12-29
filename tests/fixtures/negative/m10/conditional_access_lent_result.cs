using System;

sealed class Node(int value)
{
    public int Value = value;
    public Node? Next;

    public Node? Following() => Next;
}

static class Program
{
    static void Main()
    {
        Node? node = new Node(1);
        Node? next = node?.Following();
        Console.WriteLine(next?.Value ?? 0);
    }
}
