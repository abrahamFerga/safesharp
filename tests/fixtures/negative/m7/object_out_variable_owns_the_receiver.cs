using System;
using System.Collections.Generic;

sealed class Item
{
    public int Id { get; }
    public int Value;

    public Item(int id)
    {
        Id = id;
        Value = id * 10;
    }
}

sealed class Node
{
    public Stack<Node> Children = new Stack<Node>();
}

static class Program
{
    static int Main()
    {
        var node = new Node();
        node.Children.Push(new Node());
        Node? top = node;
        top.Children.TryPop(out top);
        return top == null ? 0 : 1;
    }
}
