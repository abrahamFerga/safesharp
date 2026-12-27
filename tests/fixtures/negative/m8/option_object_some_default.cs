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
        var some = default(Some<Node>);
        return some.Value == null ? 1 : 0;
    }
}
