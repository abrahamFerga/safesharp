sealed class Node
{
    public int Value;
    public Node? Next;

    public Node(int value, Node? next)
    {
        Value = value;
        Next = next;
    }

    public Node? Find(int value)
    {
        if (Value == value)
        {
            return this;
        }

        if (Next == null)
        {
            return null;
        }

        return Next.Find(value);
    }
}

sealed class Chain
{
    public Node? Head;

    public Node? First() => Head;

    public Node? this[int index]
    {
        get
        {
            ref Node? n = ref Head;
            while (n != null && index > 0)
            {
                n = ref n.Next;
                index--;
            }

            return n;
        }
    }

    public void Push(int value)
    {
        Head = new Node(value, Head);
    }
}

static class Program
{
    static Node? Peek(in Chain c) => c.Head;

    static Node? Front(ref Chain c) => c.Head;

    static Node? Second(ref Chain c)
    {
        var f = c.First();
        if (f == null)
        {
            return null;
        }

        return f.Next;
    }

    static int Main()
    {
        var c = new Chain();
        c.Push(2);
        c.Push(1);
        Front(ref c)!.Value = 4;
        Second(ref c)!.Value += 3;
        return Peek(in c)!.Value * 10 + Second(ref c)!.Value;
    }
}
