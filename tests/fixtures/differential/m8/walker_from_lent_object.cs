sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next) { Value = value; Next = next; }
}

sealed class Chain
{
    public Node? Head;
    public void Push(int value) { Head = new Node(value, Head); }
    public Node? First() => Head;

    public Node? Second()
    {
        var x = First();
        ref Node? n = ref x!.Next;
        return n;
    }
}

static class Program
{
    static int Main()
    {
        var c = new Chain();
        c.Push(3); c.Push(2); c.Push(1);
        c.Second()!.Value = 7;
        return c.Head!.Next!.Value;
    }
}
