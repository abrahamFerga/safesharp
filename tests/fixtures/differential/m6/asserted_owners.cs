using System;

struct Point { public int X; public int Y; public void Move() { X++; Y--; } }

sealed class Node
{
    public int Value;
    public Point Place;
    public int[]? Items;
    public Node? Next;

    public int Double() => Value * 2;

    public void Grow(int by) { Value += by; }

    public int this[int index] { get => Value + index; set => Value = value - index; }

    public int Half { get => Value / 2; set => Value = value * 2; }
}

static class Program
{
    static Node? Make(int value) => value == 0 ? null : new Node { Value = value, Items = new int[3] };

    static void Add(ref int target, int amount) => target += amount;

    static int Main()
    {
        Console.WriteLine(Make(3)!.Value);
        Console.WriteLine(Make(4)!.Double());
        Node? n = Make(5);
        n!.Next = Make(6);
        n.Next!.Grow(10);
        Console.WriteLine(n.Next.Value);
        n.Next = Make(7);
        n.Next!.Value = 8;
        n.Next.Items![1] = 9;
        n.Next.Next = Make(1);
        (n.Next.Next!).Place.Move();
        n.Next.Next!.Place.X += 5;
        n.Next.Next.Next = Make(2);
        Add(ref n.Next.Next.Next!.Value, 40);
        Console.WriteLine(n.Next.Next.Next.Value);
        n.Next.Next.Next = Make(2);
        n.Next.Next.Next!.Half = 30;
        n.Next.Next.Next = n.Next.Next.Next;
        n.Next.Next.Next![1] = n.Next.Next.Next[2];
        Console.WriteLine(n.Next.Next.Next.Half);
        int sum = 0;
        foreach (int item in n.Next.Items!)
        {
            sum += item;
        }

        Console.WriteLine(sum + n.Next.Items!.Length);
        return n.Next.Next.Place.X * 10 - n.Next.Next.Place.Y;
    }
}
