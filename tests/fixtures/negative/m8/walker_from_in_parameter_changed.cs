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
}

static class Program
{
    static Node? At(in Chain c, int i)
    {
        ref Node? n = ref c.Head;
        while (n != null && i > 0)
        {
            n = ref n.Next;
            i--;
        }

        return n;
    }

    static int Main()
    {
        var c = new Chain();
        c.Push(2);
        c.Push(1);
        int a = At(in c, 1)!.Value;
        At(in c, 0)!.Value = 5;
        return a * 10 + c.Head!.Value;
    }
}
