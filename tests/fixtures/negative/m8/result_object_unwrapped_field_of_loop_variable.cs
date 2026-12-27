using System.Collections.Generic;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

sealed class Holder
{
    public Result<Node, int> Content;
    public Holder(Node node) { Content = new Ok<Node>(node); }
    public int Reset() { Content = new Err<int>(5); return 1; }

    public Node Take()
    {
        Node node = Content.Unwrap();
        Content = new Err<int>(1);
        return node;
    }
}

static class Program
{
    static int Main()
    {
        var list = new List<Holder> { new Holder(new Node(3)) };
        int sum = 0;
        foreach (var holder in list) { sum += holder.Content.Unwrap().Value; }
        return sum;
    }
}
