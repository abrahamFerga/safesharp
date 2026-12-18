sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next) { Value = value; Next = next; }
    public Node? Following() => Next;
    public Node? Successor => Next;
}

sealed class Chain
{
    public Node? Head;
    public Node? First() => Head;
    public void Push(int value) { Head = new Node(value, Head); }
}

static class Program
{
    static int Main()
    {
        var c = new Chain();
        c.Push(3);
        c.Push(2);
        c.Push(1);
        var n = c.First();
        while (n != null)
        {
            n.Value *= 10;
            n = n.Following();
        }

        var m = c.First();
        while (m != null)
        {
            m.Value += 1;
            m = m.Successor;
        }

        return c.Head!.Value + c.Head.Next!.Value + c.Head.Next.Next!.Value;
    }
}
