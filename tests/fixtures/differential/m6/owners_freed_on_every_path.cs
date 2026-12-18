using System;

sealed class Node { public int Value; public Node? Next; public int[]? Items; }

static class Program
{
    static Node? Make(int value) => value % 3 == 0
        ? null
        : new Node { Value = value, Next = Make(value - 1), Items = value % 2 == 0 ? new int[value] : null };

    static int Use(Node? node, bool isKept, ref Node? kept)
    {
        if (node == null)
        {
            return 0;
        }

        if (isKept)
        {
            kept = node;
            return 1;
        }

        if (node.Value > 5)
        {
            node.Next = null;
            return 2;
        }

        Node? rest = node.Next;
        node = Make(2);
        return rest == null ? 3 : 4;
    }

    static int Main()
    {
        Node? kept = null;
        int result = 0;
        for (int i = 0; i < 12; i++)
        {
            result = result * 3 + Use(Make(i), i % 4 == 2, ref kept);
            if (i == 9)
            {
                continue;
            }

            var node = Make(i);
            if (node == null)
            {
                continue;
            }

            if (i == 10)
            {
                break;
            }

            node.Items = null;
            kept = i % 2 == 0 ? node : new Node { Value = i * 100, Next = node };
        }

        Make(5);
        _ = Make(5);
        Console.WriteLine(result);
        return kept == null ? 0 : kept.Value;
    }
}
