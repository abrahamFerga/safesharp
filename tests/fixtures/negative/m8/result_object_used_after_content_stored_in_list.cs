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
    static Result<Node, int> Make(int value)
    {
        if (value < 0) { return new Err<int>(value); }
        return new Ok<Node>(new Node(value));
    }

    static int Main()
    {
        var list = new List<Node>();
        var result = Make(3);
        if (result is not Ok<Node> ok) { return 1; }
        list.Add(ok.Value);
        return list.Count + (result.IsOk ? 1 : 0);
    }
}
