using System;
using System.Diagnostics.Contracts;

sealed class Node(int value)
{
    public int Value = value;
    public Node? Next;
}

sealed class Owner(Node node)
{
    public Node Take()
    {
        var taken = node;
        return taken;
    }

    public void Give() => Program.Use(node);
}

static class Program
{
    public static void Use(Node node) => node.Value++;


    static void Main()
    {
        var owner = new Owner(new Node(1));
        owner.Give();
        Console.WriteLine(owner.Take().Value);
    }
}
