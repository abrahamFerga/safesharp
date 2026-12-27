using System;

// Whether a pattern takes the case depends on what the methods of the case do, not on whether they are 'readonly'.
sealed class Node { public int Value; public Node(int value) { Value = value; } public void Raise() { Value++; } }

struct Inner
{
    public int Number;
    public Node? Node;
    public void Up() { Number++; }
    public int Read() => Number;
    public void Touch() { if (Node != null) { Node.Raise(); } }
}

struct Good
{
    public Node? Value;
    public int Count;
    public Inner Inner;

    public Good(int value) { Value = new Node(value); Count = value; Inner = new Inner { Number = value, Node = new Node(value) }; }

    // These change nothing in the struct itself, but nobody wrote 'readonly'.
    public int Read() => Count + Inner.Read();
    public int Objects() => (Value == null ? 0 : Value.Value) + (Inner.Node == null ? 0 : Inner.Node.Value);
    public void RaiseObjects() { if (Value != null) { Value.Raise(); } Inner.Touch(); }
    public Node? Lend() => Value;

    // These do, directly, through a part, through another method or by a reference.
    public void Bump() { Count++; }
    public void UpInner() { Inner.Up(); }
    public void Indirect(int depth) { if (depth > 0) { Indirect(depth - 1); } else { UpInner(); } }
    public void ByReference() { Program.Add(ref Count); }
    public Node? Give() { var value = Value; Value = null; return value; }
}

union Outcome(Good, Node)
{
    public readonly int Look() => this switch { Good g => g.Read() * 100 + g.Objects(), Node n => n.Value };
}

static class Program
{
    public static void Add(ref int number) { number += 10; }

    // The union is used afterwards, so each of these patterns must lend.
    static int Lends(ref Outcome outcome)
    {
        int sum = 0;
        if (outcome is Good a) { sum += a.Read(); }
        if (outcome is Good b) { sum += b.Objects(); }
        if (outcome is Good c) { c.RaiseObjects(); sum += c.Objects(); }
        if (outcome is Good d) { d.Inner.Touch(); d.Lend()!.Raise(); }
        if (outcome is Node e) { e.Raise(); }
        return sum;
    }

    static int Takes(Outcome outcome, int how)
    {
        if (outcome is Good good)
        {
            if (how == 0) { good.Bump(); }
            if (how == 1) { good.UpInner(); }
            if (how == 2) { good.Indirect(2); }
            if (how == 3) { good.ByReference(); }
            if (how == 4) { good.Inner.Up(); }
            if (how == 5) { var given = good.Give(); return given!.Value + good.Objects(); }
            return good.Read();
        }

        return -1;
    }

    static int BumpOnly(Outcome outcome)
    {
        if (outcome is Good good) { good.Bump(); outcome = good; }
        return outcome.Look();
    }

    static void Main()
    {
        Outcome outcome = new Good(3);
        Console.WriteLine($"{Lends(ref outcome)} {outcome.Look()}");
        Console.WriteLine($"{Lends(ref outcome)} {outcome.Look()}");
        outcome = new Node(5);
        Console.WriteLine($"{Lends(ref outcome)} {outcome.Look()}");
        for (int i = 0; i < 7; i++) { Console.WriteLine(Takes(new Good(i + 1), i)); }
        Console.WriteLine($"{BumpOnly(new Good(2))} {BumpOnly(new Node(2))}");
    }
}
