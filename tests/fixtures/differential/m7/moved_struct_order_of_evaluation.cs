using System;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Box
{
    public Node? Node;
    public int Number;
    public Box(int value) { Node = new Node(value); Number = value; Console.Write($"new{value} "); }
    public readonly int Value => (Node == null ? 0 : Node.Value) + Number;
}

struct Two { public Box A; public Box B; }

static class Program
{
    static int Say(int value) { Console.Write($"say{value} "); return value; }

    static Box Next(Box box) { Console.Write($"next{box.Number} "); box.Number++; return box; }

    static int Use(Box box) { Console.Write($"use{box.Number} "); return box.Value; }

    static int Three(Box a, int b, in Box c) => a.Value * 100 + b * 10 + c.Value;

    static Box Change(ref Two two, int value) { two.B.Number += value; return new Box(value); }

    static Node? Exchanged(Node? node, int value) { Console.Write(node == null ? "null " : $"{node.Value} "); return new Node(value); }

    static int Main()
    {
        var c = new Box(1);
        Console.WriteLine(Three(new Box(Say(2)), Say(3), in c));
        Console.WriteLine(Three(c: in c, b: Say(4), a: new Box(5)));

        // The number is read before the struct moves.
        var d = new Box(6);
        Console.WriteLine(d.Number + Use(d));

        d = Next(Next(c));
        Console.WriteLine(d.Value);
        d.Node = Exchanged(d.Node, 20);
        d = new Box { Node = Exchanged(d.Node, 30), Number = Say(d.Number) };
        Console.WriteLine(d.Value);

        var two = new Two { B = new Box(Say(7)), A = Next(d) };
        two.A = Change(ref two, 8);
        two.A = Next(two.A);
        two = new Two { A = two.B, B = two.A };
        Console.WriteLine($"{two.A.Value} {two.B.Value}");
        two.B.Node!.Value += two.B.Number + Say(2);
        Console.WriteLine($"{two.A.Value} {two.B.Value}");
        return (Use(Next(two.A)) + Use(two.B)) % 100;
    }
}
