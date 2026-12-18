using System;

struct Point { public int X; public int Y; }

sealed class Node
{
    public int Value;
    public Point Place;
    public int[]? Items;
    public Node? Next;

    public int Add(int a, int b) => Value += a + b;
}

static class Program
{
    static int Say(int value) { Console.Write(value); Console.Write(' '); return value; }

    static Node? Make(string name, int value)
    {
        Console.Write(name);
        Console.Write(' ');
        return new Node { Value = value, Items = new int[4], Next = new Node { Value = value + 1, Items = new int[2] } };
    }

    static int Main()
    {
        Make("a", 1)!.Value = Say(2);
        Make("b", 1)!.Place.X = Say(3);
        Make("c", 1)!.Items![Say(1)] = Say(4);
        Make("d", 1)!.Next!.Items![Say(0)] += Say(5);
        Console.WriteLine(Make("e", 1)!.Next!.Add(Say(6), Say(7)));
        Console.WriteLine(Make("f", 1)!.Items![Say(3)] + Say(8));
        Console.WriteLine(Make("g", 5)!.Next!.Value);
        return 0;
    }
}
