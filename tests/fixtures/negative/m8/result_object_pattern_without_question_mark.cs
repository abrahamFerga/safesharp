using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        Result<Node?, int> result = new Ok<Node?>(null);
        return result is Ok<Node> ok ? ok.Value.Value : 0;
    }
}
