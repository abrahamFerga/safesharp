struct Counter
{
    public int X;
    public void Bump() { X++; }
}

sealed class Node
{
    public Counter S;
    public int Value;
    public Node? Next;
    public Node(int value, Node? next) { Value = value; Next = next; }
}

sealed class Chain
{
    public Node? Head;
    public void Push(int value) { Head = new Node(value, Head); }

    public Node? Get(int i)
    {
        ref Node? n = ref Head;
        while (n != null && i > 0)
        {
            n.S.Bump();
            ref int v = ref n.Value;
            v = v + 100;
            n = ref n.Next;
            i--;
        }

        return n;
    }
}

static class Program
{
    static int Main()
    {
        var c = new Chain();
        c.Push(1);
        c.Push(2);
        int v = c.Get(1)!.Value;
        return v * 10 + c.Head!.S.X;
    }
}
