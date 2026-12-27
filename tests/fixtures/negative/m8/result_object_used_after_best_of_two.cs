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

    static Result<Node, int> Best(Result<Node, int> first, Result<Node, int> second)
    {
        if (first is Ok<Node> a && second is Ok<Node> b)
        {
            if (a.Value.Value > b.Value.Value) { return a; }
            return b;
        }

        return first;
    }

    static int Main()
    {
        return Best(Make(3), Make(-5)).IsOk ? 1 : 0;
    }
}
