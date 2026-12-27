using System.Collections.Generic;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var queue = new Queue<Option<Node>>();
        return queue.Count;
    }
}
