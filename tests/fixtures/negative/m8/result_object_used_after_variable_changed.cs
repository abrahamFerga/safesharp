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
        var result = Make(3);
        if (result is Ok<Node> ok)
        {
            ok = new Ok<Node>(new Node(9));
            if (ok.Value.Value != 9) { return 1; }
        }

        return result.IsOk ? 1 : 0;
    }
}
