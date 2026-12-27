using System;

// A pattern that only looks at the case lends it: the union stays complete, whatever the pattern is.
sealed class Node
{
    public int X;
    public Node? Next;
    public Node(int x, Node? next) { X = x; Next = next; }
}

struct Circle
{
    public Node? Center;
    public int Radius;
    public Circle(Node? center, int radius) { Center = center; Radius = radius; }
    public int Size() => Radius * (Center == null ? 1 : Center.X);
}

struct Square { public int Side; public Square(int side) { Side = side; } }

union Shape(Circle, Square, Node)
{
    public bool IsCircle => this is Circle;

    public int Size() => this switch
    {
        Circle c => c.Center == null ? c.Radius : c.Center.X * c.Radius,
        Square s => s.Side * s.Side,
        Node n => n.X,
    };

    public readonly int Corners()
    {
        if (this is not Square) { return 0; }
        return 4;
    }
}

static class Program
{
    static string Name(in Shape shape)
    {
        switch (shape)
        {
            case Circle circle: return $"circle {circle.Radius}";
            case Square: return "square";
            default: return "node";
        }
    }

    static int Inspect(in Shape shape)
    {
        int result = shape is Node ? 1 : 0;
        if (shape is Circle or Node) { result += 10; }
        if (shape is not (Circle or Node)) { result += 100; }
        if (shape is Circle _) { result += 1000; }
        if (shape is Circle circle && circle.Radius > 4 && circle.Center != null) { result += circle.Center.X * 10000; }
        if (shape is Node == false && shape.IsCircle) { result += 5; }
        return result;
    }

    static void Main()
    {
        for (int i = 0; i < 4; i++)
        {
            Shape shape = new Square(i);
            if (i == 1) { shape = new Circle(new Node(3, null), 5); }
            if (i == 2) { shape = new Node(7, new Node(8, null)); }
            if (i == 3) { shape = new Circle(null, 2); }
            Console.WriteLine($"{Name(in shape)} {Inspect(in shape)} {shape.Size()} {shape.Corners()}");

            // The same case twice at a time, and the union while both are used.
            if (shape is Circle a && shape is Circle b)
            {
                Console.WriteLine(a.Radius + b.Size() * 100 + shape.Size() * 10000);
            }

            if (shape is Node first && first.Next != null)
            {
                Console.WriteLine($"{first.X} {first.Next.X} {shape.Size()}");
            }

            int size = shape is Node node ? node.X : shape is Circle circle ? circle.Size() : -1;
            Console.WriteLine($"{size} {shape is Square}");
        }
    }
}
