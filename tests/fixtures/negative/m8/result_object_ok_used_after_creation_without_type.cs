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
        var ok = new Ok<Node>(new Node(3));
        Result<Node, int> result = new(ok);
        return result.IsOk ? ok.Value.Value : 0;
    }
}
