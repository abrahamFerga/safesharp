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
        var d = new Chain();
        c.Push(1);
        d.Push(2);
        var n = c.First();
        n = d.First();
        return n!.Value;
    }
}
