using System;

sealed class Node { public int Value; public Node? Next; }

sealed class Slot
{
    public Node? Item;

    public int TakeOr(int other)
    {
        var item = Item;
        if (item == null)
        {
            return Item == null ? other : -1;
        }

        Item = null;
        return item.Value;
    }

    public int Exchange(Node? next)
    {
        var old = Item;
        Item = next;
        return old is not null ? old.Value : 0;
    }
}

static class Program
{
    static int Second(ref Node? list)
    {
        var first = list;
        if (first is null)
        {
            return 0;
        }

        var second = first.Next;
        if (second != null)
        {
            int value = second.Value;
            first.Next = second;
            list = first;
            return value;
        }

        list = first;
        return list.Value;
    }

    static int Main()
    {
        var slot = new Slot();
        Console.WriteLine(slot.TakeOr(1));
        Console.WriteLine(slot.Exchange(new Node { Value = 2 }));
        Console.WriteLine(slot.Exchange(new Node { Value = 3 }));
        Console.WriteLine(slot.TakeOr(4));
        Console.WriteLine(slot.TakeOr(5));
        Console.WriteLine(slot.Exchange(null));
        Node? list = null;
        Console.WriteLine(Second(ref list));
        list = new Node { Value = 6 };
        Console.WriteLine(Second(ref list));
        list = new Node { Value = 6, Next = new Node { Value = 7 } };
        Console.WriteLine(Second(ref list));
        return list == null ? 0 : 1;
    }
}
