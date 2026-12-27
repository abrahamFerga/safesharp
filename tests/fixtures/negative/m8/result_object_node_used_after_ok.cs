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
        var node = new Node(3);
        Result<Node, int> result = new Ok<Node>(node);
        node.Value = 5;
        return result.IsOk ? 1 : 0;
    }
}
