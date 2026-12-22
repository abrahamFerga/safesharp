using System;

sealed class Node
{
    public int Value;
    public Node? Next;
}

sealed class Shelf
{
    public Node? Head = new Node();
    public int[] Numbers = new int[3];

    public Node? First() => Head;

    public int[] Items() => Numbers;
}

static class Program
{
    static int Main()
    {
        var s = new Shelf();
        ref int v = ref s.First()!.Value;
        v = 7;
        ref Node? r = ref s.First()!.Next;
        r = new Node();
        ref int e = ref s.Items()[0];
        e = 5;
        var a = s.Items();
        ref int f = ref a[1];
        f = 3;
        var n = s.First();
        ref int w = ref n!.Value;
        w += 1;
        Console.WriteLine($"{s.Head!.Value} {s.Head.Next != null} {s.Numbers[0]} {s.Numbers[1]}");
        return 0;
    }
}
