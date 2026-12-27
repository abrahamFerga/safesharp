using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Slot
{
    public Node? Node;
    public string? Name;
    public int Count;

    public void Fill(int value) { Node = new Node(value); Count++; }
    public void Clear() { this.Node = null; Name = null; }
}

struct Pair { public Slot Left; public Slot Right; }

static class Program
{
    static Slot Make(int value, string name) => new Slot { Node = new Node(value), Name = name, Count = 1 };

    static string Show(in Slot slot) => $"{(slot.Node == null ? "none" : $"{slot.Node.Value}")}/{slot.Name ?? "-"}/{slot.Count}";

    static string ShowPair(in Pair pair) => Show(in pair.Left) + " " + Show(in pair.Right);

    static void Exchange(ref Slot a, ref Slot b)
    {
        var c = a;
        a = b;
        b = c;
    }

    static void Replace(ref Slot slot, Slot by) { slot = by; }

    // The old value moves out, and a new one takes its place.
    static Slot Take(ref Slot slot)
    {
        var old = slot;
        slot = default;
        slot.Count = old.Count + 100;
        return old;
    }

    static void Twice(ref Slot slot) { Change(ref slot); Change(ref slot); }

    static void Change(ref Slot slot)
    {
        if (slot.Node != null) { slot.Node.Value *= 2; }
        slot.Name += "x";
    }

    static bool TryMake(int value, out Slot slot)
    {
        if (value < 0) { slot = default; return false; }
        slot = Make(value, "made");
        return true;
    }

    static void Split(Pair pair, out Slot left, out Slot right) { left = pair.Left; right = pair.Right; }

    static int Main()
    {
        var a = Make(1, "a");
        var b = Make(2, "b");
        Exchange(ref a, ref b);
        Console.WriteLine($"{Show(in a)} {Show(in b)}");
        Twice(ref a);
        Replace(ref b, Make(3, "c"));
        Console.WriteLine($"{Show(in a)} {Show(in b)}");

        var taken = Take(ref b);
        Console.WriteLine($"{Show(in taken)} {Show(in b)}");
        b.Fill(9);
        Replace(ref taken, b);
        Console.WriteLine(Show(in taken));

        var pair = new Pair { Left = a, Right = taken };
        Exchange(ref pair.Left, ref pair.Right);
        Console.WriteLine(ShowPair(in pair));
        ref Slot right = ref pair.Right;
        right.Clear();
        right.Fill(20);
        Change(ref right);
        Console.WriteLine(ShowPair(in pair));
        ref readonly Slot left = ref pair.Left;
        Console.WriteLine(Show(in left) + left.Count);
        ref Node? node = ref pair.Left.Node;
        node = new Node(77);
        node.Value++;
        Console.WriteLine(ShowPair(in pair));

        Split(pair, out a, out var last);
        Console.WriteLine($"{Show(in a)} {Show(in last)}");
        for (int i = -1; i < 2; i++)
        {
            Console.WriteLine($"{TryMake(i, out var made)} {Show(in made)}");
            TryMake(i, out last);
        }

        TryMake(5, out _);
        Console.WriteLine(Show(in last));
        return 0;
    }
}
