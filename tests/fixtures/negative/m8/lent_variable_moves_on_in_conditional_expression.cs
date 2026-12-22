sealed class Node
{
    public int Value;
    public Node? Next;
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
        var n = c.First();
        n = b ? n!.Next : null;
        return n == null ? 1 : 2;
    }
}
