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
    static int Main()
    {
        var c = new Chain();
        c.Push(7);
        c.Push(5);
        c.Push(3);
        int missing = 0;
        if (c.Head!.Find(4) == null)
        {
            missing = 1;
        }

        var found = c.Head!.Find(5);
        if (found != null)
        {
            found.Value = 50;
        }

        return missing + c[1]!.Value;
    }
}
