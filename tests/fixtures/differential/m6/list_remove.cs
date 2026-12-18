using System;

sealed class Node
{
    public int Value;
    public Node? Next;
}

static class Program
{
    static int RemoveAll(ref Node? list, int value)
    {
        int removed = 0;
        ref Node? slot = ref list;
        while (slot != null)
        {
            if (slot.Value == value)
            {
                var node = slot;
                slot = node.Next;
                removed++;
            }
            else
            {
                slot = ref slot.Next;
            }
        }

        return removed;
    }

    static int Main()
    {
        Node? list = null;
        for (int i = 0; i < 9; i++)
        {
            var node = new Node { Value = i % 3 };
            node.Next = list;
            list = node;
        }

        Console.WriteLine(RemoveAll(ref list, 1));
        Console.WriteLine(RemoveAll(ref list, 2));
        Console.WriteLine(RemoveAll(ref list, 7));
        int count = 0;
        for (ref readonly Node? node = ref list; node != null; node = ref node.Next)
        {
            count += 10 + node.Value;
        }

        Console.WriteLine(RemoveAll(ref list, 0));
        return list == null ? count : -1;
    }
}
