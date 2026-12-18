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

    public Node? this[int i]
    {
        get
        {
            ref Node? n = ref Head;
            while (n is not null && i > 0) { n = ref n.Next; i--; }
            return n;
        }
    }
}

static class Program
{
    static int Main()
    {
        var c = new Chain();
        c.Push(3); c.Push(2); c.Push(1);
        var a = c[0];
        var b = c[2];
        return a!.Value * 10 + b!.Value;
    }
}
