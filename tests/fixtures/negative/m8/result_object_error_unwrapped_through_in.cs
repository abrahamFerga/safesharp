using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

static class Program
{
    static int Take(in Result<int, Node> result) => result.UnwrapErr().Value;

    static int Main()
    {
        Result<int, Node> result = new Err<Node>(new Node(3));
        return Take(in result);
    }
}
