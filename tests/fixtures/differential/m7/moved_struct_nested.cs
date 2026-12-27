using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Inner
{
    public Node? Node;
    public int Number;
    public Inner(int value) { Node = new Node(value); Number = value; }
    public readonly int Sum() => (Node == null ? 0 : Node.Value) + Number;
    public void Add(int value) { Number += value; if (Node != null) { Node.Value += value; } }
}

struct Plain { public int A; public string? Text; }

struct Middle
{
    public Inner First;
    public Plain Plain;
    public Inner Second;
    public readonly int Sum() => First.Sum() * 10 + Second.Sum() + Plain.A;
}

struct Outer
{
    public int Depth;
    public Middle Middle;
    public Inner Last { get; set; }
    public readonly int Sum() => Middle.Sum() + Last.Sum() * 1000 + Depth;
}

static class Program
{
    static Outer Make(int start)
    {
        var outer = new Outer { Depth = start };
        outer.Middle.First = new Inner(start + 1);
        outer.Middle.Second = new Inner(start + 2);
        outer.Middle.Plain.Text = "plain " + start;
        outer.Last = new Inner(start + 3);
        return outer;
    }

    static Inner Second(Middle middle) => middle.Second;

    static Inner Deep(Outer outer) { outer.Middle.First.Add(1); return outer.Middle.First; }

    static int Main()
    {
        var outer = Make(1);
        Console.WriteLine($"{outer.Sum()} {outer.Middle.Plain.Text}");

        // A copy of a part that moves nothing.
        var plain = outer.Middle.Plain;
        plain.A = 5;
        plain.Text += "!";
        Console.WriteLine($"{outer.Middle.Plain.A} {outer.Middle.Plain.Text} {plain.A} {plain.Text}");
        outer.Middle.Plain = plain;

        outer.Middle.First.Add(10);
        outer.Middle.Second.Node!.Value = 50;
        Console.WriteLine(outer.Sum());

        // A struct moves out of a struct in a struct, and another one takes its place.
        var first = outer.Middle.First;
        first.Add(100);
        outer.Middle.First = outer.Middle.Second;
        outer.Middle.Second = first;
        Console.WriteLine(outer.Sum());

        var middle = outer.Middle;
        Console.WriteLine($"{outer.Depth} {outer.Last.Sum()} {middle.Sum()}");
        outer.Middle = middle;
        Console.WriteLine(outer.Sum());

        // Only a part goes on, and the rest is freed.
        Console.WriteLine(Second(Make(2).Middle).Sum());
        Console.WriteLine(Deep(Make(3)).Sum());
        Console.WriteLine(Second(outer.Middle).Sum());
        Console.WriteLine(outer.Last.Sum() + outer.Depth);

        outer = Make(4);
        outer.Middle = default;
        Console.WriteLine($"{outer.Sum()} {outer.Middle.First.Node == null} {outer.Middle.Plain.Text ?? "none"}");
        return 0;
    }
}
