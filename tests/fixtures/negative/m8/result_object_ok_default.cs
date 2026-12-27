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
        Ok<Node> ok = default;
        return ok.Value == null ? 1 : 0;
    }
}
