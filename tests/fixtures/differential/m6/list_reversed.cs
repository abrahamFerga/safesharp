using System;

sealed class Node
{
    public int Value;
    public Node? Next;
}

static class Program
{
    static Node? Reverse(Node? list)
    {
        Node? result = null;
        while (list != null)
        {
            var rest = list.Next;
            list.Next = result;
            result = list;
            list = rest;
        }

        return result;
    }

    static Node? Range(int count)
    {
        Node? list = null;
        while (count > 0)
        {
            list = new Node { Value = count, Next = list };
            count--;
        }

        return list;
    }

    static int Digits(in Node? list) => Digits(in list, 0);

    static int Digits(in Node? list, int before) => list == null ? before : Digits(in list.Next, before * 10 + list.Value);

    static int Main()
    {
        var list = Range(5);
        Console.WriteLine(Digits(in list));
        list = Reverse(list);
        Console.WriteLine(Digits(in list));
        list = Reverse(Reverse(list));
        int result = Digits(in list);
        Console.WriteLine(result);
        return result % 100;
    }
}
