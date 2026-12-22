sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next) { Value = value; Next = next; }
}

static class Program
{
    static int Length(Node? n) => n == null ? 0 : 1 + Length(n.Next);

    static int Main()
    {
        var a = new Node?[] { new Node(1, new Node(2, null)) };
        return Length(a[0]!.Next);
    }
}
