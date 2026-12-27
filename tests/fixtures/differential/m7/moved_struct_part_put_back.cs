using System;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next) { Value = value; Next = next; }
}

struct Chain
{
    public Node? Head;
    public int Count;

    public void Push(int value)
    {
        Head = new Node(value, Head);
        Count++;
    }

    public void PushSlowly(int value)
    {
        var node = new Node(value, null);
        node.Next = Head;
        Head = node;
        Count++;
    }

    public bool TryPop(out int value)
    {
        value = 0;
        var node = Head;
        if (node == null) { return false; } // Head is null as well.
        Head = node.Next;
        value = node.Value;
        Count--;
        return true;
    }

    public Node? TakeAll()
    {
        var all = Head;
        Head = null;
        Count = 0;
        return all;
    }

    public void Reverse()
    {
        Node? done = null;
        var rest = Head;
        while (rest != null)
        {
            var next = rest.Next;
            rest.Next = done;
            done = rest;
            rest = next;
        }

        Head = done;
    }

    public readonly string Show()
    {
        string text = Count + ":";
        ref readonly Node? at = ref Head;
        while (at != null) { text += " " + at.Value; at = ref at.Next; }
        return text;
    }
}

struct Two { public Chain A; public Chain B; public string? Name; }

static class Program
{
    static int Length(Node? node) { int n = 0; while (node != null) { n++; node = node.Next; } return n; }

    static void Exchange(ref Two two)
    {
        var a = two.A;
        two.A = two.B;
        two.B = a;
    }

    static void Renew(ref Chain chain)
    {
        var head = chain.Head;
        chain.Head = new Node(Length(head), null);
        chain.Count = 1;
    }

    static int Main()
    {
        var chain = new Chain();
        for (int i = 0; i < 5; i++)
        {
            chain.Push(i);
            chain.PushSlowly(i * 10);
        }

        Console.WriteLine(chain.Show());
        chain.Reverse();
        chain.TryPop(out int first);
        chain.TryPop(out int second);
        Console.WriteLine($"{first} {second} {chain.Show()}");

        // The other fields can be used while a part is gone.
        var head = chain.Head;
        chain.Count += 100;
        Console.WriteLine($"{chain.Count} {Length(head)}");
        chain.Head = null;
        Console.WriteLine(chain.Show());

        var two = new Two { Name = "two" };
        two.A.Push(1);
        two.A.Push(2);
        two.B.Push(3);
        Exchange(ref two);
        Console.WriteLine($"{two.A.Show()} {two.B.Show()} {two.Name}");
        Renew(ref two.B);
        Console.WriteLine(two.B.Show());

        var b = two.B;
        two.B = two.A;
        two.A = b;
        two.A.Reverse();
        Console.WriteLine($"{two.A.Show()} {two.B.Show()}");
        Console.WriteLine(Length(two.B.TakeAll()) + two.B.Count);

        // Never put back: what is left is freed at the end.
        var rest = two.A.Head;
        Console.WriteLine($"{Length(rest)} {two.A.Count} {two.Name}");
        while (two.B.TryPop(out _)) { }
        return 0;
    }
}
