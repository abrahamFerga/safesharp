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

    static int Take(ref Result<Node, int> result) => result.Unwrap().Value;

    static int Main()
    {
        var result = Make(3);
        return Take(ref result) + (result.IsOk ? 1 : 0);
    }
}
