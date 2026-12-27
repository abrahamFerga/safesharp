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
        var result = new Result<Node, int>(ok);
        return result.IsOk ? ok.Value.Value : 0;
    }
}
