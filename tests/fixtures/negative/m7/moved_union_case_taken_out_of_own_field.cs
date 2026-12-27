sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

struct Circle
{
    public Node? Center;
    public int Radius;
    public Circle(int value) { Center = new Node(value); Radius = value; }
    public readonly int Size() => Radius + (Center == null ? 0 : Center.Value);
    public void Grow() { Radius++; }
    public void Clear() { Center = null; }
    public void GrowTwice() { Grow(); Grow(); }
}

struct Square
{
    public int Side;
    public Square(int side) { Side = side; }
}

union Shape(Circle, Square, Node)
{
    public readonly int Size() => this switch { Circle c => c.Size(), Square s => s.Side, Node n => n.Value };
    public void Clear() { this = new Square(0); }
    public void Raise() { if (this is Node n) { n.Value++; } }
}

sealed class Holder
{
    public Shape Shape;
    public Holder(Shape shape) { Shape = shape; }
    public int Clear() { Shape = new Square(0); return 1; }
}

sealed class Worker
{
    private Shape _state;
    public Worker(Shape state) { _state = state; }
    public int Take()
    {
        if (_state is Node node) { return node.Next == null ? Give(node) : 0; }
        return 0;
    }

    private static int Give(Node node) => node.Value;
}

static class Program
{
    static int Use(Shape shape) => shape.Size();
    static int UseNode(Node? node) => node == null ? 0 : node.Value;
    static int Clear(ref Shape shape) { shape = new Square(0); return 100; }
    static int Two(int a, int b) => a * 10 + b;

    static int Main()
    {
        return new Worker(new Node(1)).Take();
    }
}
