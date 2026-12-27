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
        Result<Node, int> result = new();
        return result.IsErr ? 1 : 0;
    }
}
