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

    static int Two(int a, int b) => a * 100 + b;

    static int Main()
    {
        var result = Make(3);
        if (Two(1, 2) > 5) { return Use(result.Unwrap()) + 1; }
        int sum = 0;
        if (result.IsOk) { sum = result.Unwrap().Value; }
        return result.IsOk ? sum : 0;
    }
}
