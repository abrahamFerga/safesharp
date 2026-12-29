using System;
using System.Collections.Generic;

sealed class Node { public int Value; public Node(int value) { Value = value; } }

struct Two { public (Node? A, Node? B) Both; }

sealed class Holder { public (Node? First, int Count) Slot; public (int[]?, string?) Data { get; set; } }

static class Program
{
    static (Node, int) Make(int n) => (new Node(n), n * 2);

    static (Node Left, Node Right) Split(Node node)
    {
        var right = new Node(node.Value + 1);
        return (node, right);
    }

    static Node First((Node, int[]) pair) => pair.Item1;

    static (List<string> Names, int[] Lengths) Build(string text)
    {
        var names = new List<string>();
        names.Add(text);
        names.Add(text + text);
        var lengths = new int[] { text.Length, 2 * text.Length };
        return (names, lengths);
    }

    static int Main()
    {
        var pair = Make(4);
        Console.WriteLine($"{pair.Item1.Value} {pair.Item2}");
        pair.Item1.Value = 6;
        pair.Item1 = new Node(pair.Item1.Value + 1);
        var (node, number) = pair;
        Console.WriteLine($"{node.Value} {number}");

        var (left, right) = Split(node);
        (left, right) = (right, left);
        Console.WriteLine($"{left.Value} {right.Value}");
        var (_, second) = Split(left);
        Console.WriteLine(second.Value);
        var first = First((second, new int[3]));
        Console.WriteLine(first.Value);

        var (names, lengths) = Build("ab");
        Console.WriteLine($"{names.Count} {names[1]} {lengths[1]}");

        var holder = new Holder();
        Console.WriteLine(holder.Slot.First == null);
        holder.Slot = (first, 3);
        holder.Slot.First!.Value++;
        Console.WriteLine($"{holder.Slot.First!.Value} {holder.Slot.Count}");
        var taken = holder.Slot.First;
        holder.Slot.First = null;
        Console.WriteLine($"{taken!.Value} {holder.Slot.First == null}");
        holder.Data = (new int[2], "d");
        Console.WriteLine($"{holder.Data.Item1!.Length} {holder.Data.Item2}");

        Two two = default;
        two.Both = (taken, null);
        (two.Both.A, two.Both.B) = (two.Both.B, two.Both.A);
        Console.WriteLine($"{two.Both.A == null} {two.Both.B!.Value}");

        for (int i = 0; i < 3; i++)
        {
            var t = Make(i);
            if (i == 1) { continue; }
            var moved = t.Item1;
            Console.Write($"{moved.Value} {t.Item2} ");
        }

        Console.WriteLine();
        return 0;
    }
}
