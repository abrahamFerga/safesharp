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

    static Node Choose(ref Result<Node, int> result, int value)
    {
        if (result is Ok<Node> ok) { return ok.Value; }
        return new Node(value);
    }

    static int Main()
    {
        var result = Make(3);
        return Choose(ref result, 0).Value;
    }
}
