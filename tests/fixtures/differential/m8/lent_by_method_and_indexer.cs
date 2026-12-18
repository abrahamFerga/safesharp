using System;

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
        c.First()!.Value = 10;
        c[1]!.Value += 5;
        var last = c[2];
        if (last != null)
        {
            last.Value = last.Value * 4;
        }

        Console.Write($"{c.First()!.Value} {c[1]!.Value} {c[2]!.Value}");
        return c.First()!.Value + c[1]!.Value + c[2]!.Value;
    }
}
