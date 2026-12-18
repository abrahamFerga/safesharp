using System;

struct Point { public int X; public int Y; public int Sum(int more) => X + Y + more; }

sealed class Node
{
    public int Value;
    public Point Place;
    public int[]? Items;
    public Node? Next;

    public int Half { get => Value / 2; set => Value = value * 2; }

    public int this[int index] { get => Value + index; set => Value = value - index; }

    public int Add(int value) => Value += value;
}

static class Program
{
    static int Say(int value) { Console.Write(value); Console.Write(' '); return value; }

    static Node? Nothing() { Console.Write("null "); return null; }

    static Node? Empty() { Console.Write("empty "); return new Node(); }

    static int Use(ref int target, int value) { Console.Write("used "); return target += value; }

    static int Main()
    {
        Console.Write("start ");
        Node? list = new Node { Value = 1, Next = new Node { Value = 2 } };
        ref readonly Node? node = ref list;
        while (true)
        {
            Say(node!.Value);
            node = ref node.Next;
        }
        Console.Write("end");
        return 0;
    }
}
