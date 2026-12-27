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

    static T Must<T>(Result<T, int> result) => result.Unwrap();

    static int Main()
    {
        return Must(Make(1)).Value;
    }
}
