using System;
using System.Diagnostics.Contracts;

sealed class Node(int value)
{
    public int Value = value;
    public Node? Next;
}

interface ITaker
{
    void Take(Node node);

    int TakeTwice(Node node)
    {
        Take(node);
        return node.Value;
    }
}

sealed class Taker : ITaker
{
    public void Take(Node node) => node.Value++;
}

sealed class Other : ITaker
{
    public void Take(Node node) => node.Value--;
}

static class Program
{
    static int Use<T>(ref T taker)
        where T : ITaker => taker.TakeTwice(new Node(1));


    static void Main()
    {
        var taker = new Taker();
        var other = new Other();
        Console.WriteLine(Use(ref taker) + Use(ref other));
    }
}
