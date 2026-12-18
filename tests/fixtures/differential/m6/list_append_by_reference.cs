using System;

sealed class Node
{
    public int Value;
    public Node? Next;
}

static class Program
{
    static void Append(ref Node? list, int value)
    {
        ref Node? slot = ref list;
        while (slot != null)
        {
            slot = ref slot.Next;
        }

        slot = new Node { Value = value };
    }

    static void AppendWithParameter(ref Node? slot, int value)
    {
        while (slot != null)
        {
            slot = ref slot.Next;
        }

        slot = new Node { Value = value };
    }

    static void Show(in Node? list)
    {
        for (ref readonly Node? node = ref list; node != null; node = ref node.Next)
        {
            Console.Write(node.Value);
            Console.Write(' ');
        }

        Console.WriteLine();
    }

    static int Main()
    {
        Node? list = null;
        Show(in list);
        Append(ref list, 1);
        Append(ref list, 2);
        AppendWithParameter(ref list, 3);
        Show(in list);
        return 0;
    }
}
