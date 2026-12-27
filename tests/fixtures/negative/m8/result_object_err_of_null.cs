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
        Result<int, Node> result = new Err<Node>(null!);
        return result.IsOk ? 1 : 0;
    }
}
