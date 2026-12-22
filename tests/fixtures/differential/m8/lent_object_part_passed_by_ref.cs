using System;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next) { Value = value; Next = next; }
}

sealed class Chain
{
    public Node? Head;
    public void Push(int value) { Head = new Node(value, Head); }
    public Node? First() => Head;
    public Node? Second() { var f = First(); if (f == null) { return null; } return f.Next; }
}

static class Program
{
    static void Add(ref int v, int amount) { v += amount; }

    static int Main()
    {
        var c = new Chain();
        c.Push(3); c.Push(2); c.Push(1);
        Add(ref c.First()!.Value, 10);
        var s = c.Second();
        Add(ref s!.Value, 20);
        var a = c.First();
        var b = c.Second();
        Console.Write(a!.Value); Console.Write(" "); Console.WriteLine(b!.Value);
        return c.Head!.Value + c.Head.Next!.Value;
    }
}
