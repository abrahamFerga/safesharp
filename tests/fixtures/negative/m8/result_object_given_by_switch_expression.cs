using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

static class Program
{
    static Result<Node, int> Choose(int kind) => kind switch
    {
        1 => new Ok<Node>(new Node(1)),
        _ => new Err<int>(kind),
    };

    static int Main()
    {
        return Choose(1).IsOk ? 1 : 0;
    }
}
