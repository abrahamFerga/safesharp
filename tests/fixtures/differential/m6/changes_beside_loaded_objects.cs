using System;

sealed class Node
{
    public int Value;
    public Node? Next;
    public int[] Items = new int[3];

    public Node(int value) { Value = value; }
}

static class Program
{
    static Node? Pop(ref Node? list)
    {
        var node = list;
        if (node != null)
        {
            list = node.Next;
            node.Next = null;
        }

        return node;
    }

    static int Clear(ref Node? list)
    {
        int had = list == null ? 0 : 1;
        list = null;
        return had;
    }

    static int Grow(ref int value) => value += 5;

    static Node? Same(Node? node) => node;

    static int Main()
    {
        var node = new Node(1);
        node.Next = new Node(2);
        node.Next.Next = new Node(3);
        node.Next = Same(node.Next);
        node.Next = Pop(ref node.Next);
        Console.WriteLine(node.Next == null ? -1 : node.Next.Value);
        node.Next = new Node(6) { Next = new Node(7) };
        node.Value = Clear(ref node.Next.Next);
        node.Value += Clear(ref node.Next) * 10;
        node.Items[node.Value % 3] = Grow(ref node.Items[1]) + Grow(ref node.Value);
        node.Items[1] += Grow(ref node.Items[1]);
        Console.WriteLine(node.Value);
        Console.WriteLine(node.Items[0]);
        Console.WriteLine(node.Items[1]);
        Console.WriteLine(node.Items[2]);
        return node.Next == null ? 0 : 1;
    }
}
