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

sealed class Cursor
{
    public int Count;

    public Node? At(in Chain c, int i)
    {
        Count++;
        ref Node? n = ref c.Head;
        while (n != null && i > 0)
        {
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
        c.Push(2);
        c.Push(1);
        var k = new Cursor();
        int a = k.At(in c, 1)!.Value;
        return a * 10 + k.Count;
    }
}
