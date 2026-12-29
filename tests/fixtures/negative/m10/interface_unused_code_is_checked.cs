using System;
using System.Diagnostics.Contracts;

sealed class Node(int value)
{
    public int Value = value;
    public Node? Next;
}

interface IUser
{
    int Use(Node node)
    {
        var other = node;
        return node.Value + other.Value;
    }
}

static class Program
{

    static void Main()
    {
        Console.WriteLine("unused");
    }
}
