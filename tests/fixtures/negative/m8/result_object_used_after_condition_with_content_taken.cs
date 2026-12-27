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

    static int Use(Node node) => node.Value;

    static int Main()
    {
        var result = Make(3);
        if (result is Ok<Node> ok && ok.Value.Value > 5) { return Use(ok.Value); }
        return result.IsOk ? 1 : 0;
    }
}
