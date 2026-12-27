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

    static int Reset(ref Result<Node, int> result) { result = new Err<int>(5); return 1; }

    static int Main()
    {
        var result = Make(3);
        if (result is Ok<Node> ok)
        {
            Reset(ref result);
            return ok.Value.Value;
        }

        return 0;
    }
}
