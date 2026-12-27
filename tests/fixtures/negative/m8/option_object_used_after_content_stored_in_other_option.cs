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
        Option<Node> option = new Some<Node>(ok.Value);
        Result<Node, int> result = ok;
        return result.IsOk && option.IsSome ? 1 : 0;
    }
}
