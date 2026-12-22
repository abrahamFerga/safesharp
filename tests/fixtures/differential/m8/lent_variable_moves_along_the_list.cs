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
        c.Push(3);
        c.Push(2);
        c.Push(1);
        var n = c.First();
        while (n != null)
        {
            n.Value = n.Value * 10;
            n = n.Next;
        }

        int total = 0;
        var m = c.First();
        while (m != null)
        {
            total += m.Value;
            m = m.Next;
        }

        return total;
    }
}
