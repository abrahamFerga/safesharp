using System;
using System.Collections.Generic;

sealed class Node
{
    public Node? Next;
    public int Value;

    public int Count()
    {
        var at = this;
        Func<int> f = () => at.Value;
        while (at.Next != null)
        {
            at = at.Next;
        }

        return f();
    }
}

static class Program
{
    static void Main()
    {
        var n = new Node();
        n.Next = new Node();
        Console.WriteLine(n.Count());
    }
}
