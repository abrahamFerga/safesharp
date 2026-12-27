using System;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next = null) { Value = value; Next = next; }
    public void Raise() { Value++; }
    public int Sum() => Next == null ? Value : Value + Next.Sum();
}

sealed class Slot
{
    private Option<Node> _content;
    public Slot() { _content = new None(); }
    public bool IsFull => _content.IsSome;
    public Result<int, string> Last { get; private set; } = new Ok<int>(0);
    public Option<Node> Spare { get; set; } = new None();

    public Result<Node, string> Take()
    {
        if (_content.IsNone) { return new Err<string>("the slot is empty"); }
        Node node = _content.Unwrap();
        _content = new None();
        return new Ok<Node>(node);
    }

    public Option<Node> Put(Node node)
    {
        var old = _content;
        _content = new Some<Node>(node);
        return old;
    }

    // Only lends the object, or gives null.
    public Node? Look()
    {
        if (_content is Some<Node> some) { return some.Value; }
        return null;
    }

    public void Raise()
    {
        if (_content is Some<Node> some) { some.Value.Raise(); }
    }
}

static class Program
{
    static void Main()
    {
        var slot = new Slot();
        Console.WriteLine($"{slot.IsFull} {slot.Take().UnwrapErr()} {slot.Look() == null}");
        Console.WriteLine(slot.Put(new Node(3)).IsNone);
        slot.Raise();
        slot.Look()!.Value += 10;
        Console.WriteLine($"{slot.IsFull} {slot.Look()!.Value}");
        Console.WriteLine(slot.Put(new Node(5)).Unwrap().Value);
        Node five = slot.Take().Unwrap();
        Console.WriteLine($"{five.Value} {slot.IsFull}");

        slot.Spare = new Some<Node>(five);
        if (slot.Spare is Some<Node> spare) { spare.Value.Raise(); }
        Node six = slot.Spare.Unwrap();
        slot.Spare = new None();
        Console.WriteLine($"{six.Value} {slot.Spare.IsSome} {slot.Last.Unwrap()}");
    }
}
