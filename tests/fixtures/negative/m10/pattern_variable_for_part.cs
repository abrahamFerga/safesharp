sealed class Node
{
    public int Value;
    public Node? Next;
}

static class Program
{
    static int Main()
    {
        var node = new Node { Next = new Node() };
        return node is { Next: { } next } ? next.Value : 1;
    }
}
