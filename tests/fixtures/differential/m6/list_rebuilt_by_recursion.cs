using System;

sealed class Node
{
    public int Value;
    public Node? Next;

    public Node(int value, Node? next) { Value = value; Next = next; }
}

static class Program
{
    static Node Insert(Node? list, int value)
    {
        if (list == null || list.Value >= value)
        {
            return new Node(value, list);
        }

        list.Next = Insert(list.Next, value);
        return list;
    }

    static Node? RemoveOdd(Node? list)
    {
        if (list == null)
        {
            return null;
        }

        list.Next = RemoveOdd(list.Next);
        if (list.Value % 2 == 0)
        {
            return list;
        }

        var rest = list.Next;
        return rest;
    }

    static void Show(in Node? list)
    {
        if (list != null)
        {
            Console.Write(list.Value);
            Console.Write(' ');
            Show(in list.Next);
        }
    }

    static int Main()
    {
        Node? list = null;
        int value = 7;
        for (int i = 0; i < 10; i++)
        {
            value = value * 5 % 23;
            list = Insert(list, value);
        }

        Show(in list);
        Console.WriteLine();
        list = RemoveOdd(list);
        Show(in list);
        return 0;
    }
}
