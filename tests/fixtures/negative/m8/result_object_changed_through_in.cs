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

    static void Raise(in Result<Node, int> result)
    {
        if (result is Ok<Node> ok) { ok.Value.Value++; }
    }

    static int Main()
    {
        var result = Make(3);
        Raise(in result);
        return result.IsOk ? 1 : 0;
    }
}
