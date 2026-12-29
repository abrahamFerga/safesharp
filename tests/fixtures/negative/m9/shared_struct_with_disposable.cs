using System;
using SafeSharp;

sealed class Item
{
    public int Number;
}

sealed class Guard : IDisposable
{
    public void Dispose()
    {
    }
}

struct Node
{
    public Shared<Guard>? Guard;
    public Shared<Node>? Next;
}

static class Program
{
    static int Main()
    {
        var node = new Node();
        return node.Next == null ? 1 : 2;
    }
}
