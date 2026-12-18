sealed class Node
{
    public int Value;
}

sealed class Chain
{
    public Node? Head = new Node();
    public Node? First() => Head;
}

static class Program
{
    static int Main()
    {
        var c = new Chain();
        bool b = c.Head != null;
        var n = b ? c.First() : null;
        return n == null ? 0 : n.Value;
    }
}
