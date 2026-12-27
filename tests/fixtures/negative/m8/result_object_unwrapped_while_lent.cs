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
            Node node = result.Unwrap();
            node.Value = 4;
            return ok.Value.Value;
        }

        return 0;
    }
}
