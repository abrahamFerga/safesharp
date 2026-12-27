using System;

// Cases that are copied or shared stay copies, also if another case makes the union move.
enum Level { Low, High }

sealed class Node { public int Value; public Node(int value) { Value = value; } }

struct Text
{
    public string? Name;
    public int Number;
    public Text(string? name, int number) { Name = name; Number = number; }
    public void Bump() { Number++; Name += "!"; }
}

readonly struct Point
{
    public Point(int x, int y) { X = x; Y = y; }
    public int X { get; }
    public int Y { get; }
}

union Item(Node, Text, Point, Level, int, char)
{
    public readonly string Show() => this switch
    {
        Node n => $"node {n.Value}",
        Text t => $"text {t.Name} {t.Number}",
        Point p => $"point {p.X} {p.Y}",
        Level l => l == Level.High ? "high" : "low",
        int i => $"int {i}",
        char c => $"char {c}",
    };
}

static class Program
{
    static Item Make(int i)
    {
        switch (i)
        {
            case 0: return new Node(1);
            case 1: return new Text("a" + i, 2);
            case 2: return new Point(3, 4);
            case 3: return Level.High;
            case 4: return 5;
            default: return 'x';
        }
    }

    static int UseNode(Node? node) => node == null ? 0 : node.Value;

    static void Main()
    {
        for (int i = 0; i < 6; i++)
        {
            Item item = Make(i);
            Console.Write(item.Show());

            // The variables of these cases are copies, so the union stays complete, whatever happens to them.
            if (item is Text text) { text.Bump(); text.Number += 10; Console.Write($", {text.Name} {text.Number}"); }
            if (item is int number) { number++; Console.Write($", {number}"); }
            if (item is Point point) { point = new Point(point.Y, point.X); Console.Write($", {point.X}"); }
            if (item is Level level) { level = Level.Low; Console.Write($", {level == Level.Low}"); }
            Console.WriteLine($", {item.Show()}");
            if (item is Node node) { Console.WriteLine(UseNode(node)); }
        }

        // They also stay when the union goes away.
        Item last = new Text("kept", 1);
        if (last is Text kept)
        {
            last = new Node(2);
            Item moved = last;
            Console.WriteLine($"{kept.Name} {kept.Number} {moved.Show()}");
        }

        Item letter = 'q';
        if (letter is char c)
        {
            Item gone = letter;
            Console.WriteLine($"{c} {gone.Show()}");
        }
    }
}
