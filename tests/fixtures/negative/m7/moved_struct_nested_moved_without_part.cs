sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

struct Pair
{
    public Node? First;
    public Node? Second;
    public int Number;
    public Pair(int value) { First = new Node(value); Second = new Node(-value); Number = value; }
    public readonly int Sum() => Number + (First == null ? 0 : First.Value);
    public void Add(int value) { Number += value; First = new Node(value); }
}

struct Outer { public Pair Inner; public int Depth; }

static class Program
{
    static int Use(Pair pair) => pair.Sum();
    static int UseNode(Node? node) => node == null ? 0 : node.Value;
    static int Look(in Pair pair) => pair.Sum();
    static void Change(ref Pair pair) { pair.Add(1); }

    static int Main()
    {
        var outer = new Outer { Inner = new Pair(1), Depth = 2 };
        int sum = UseNode(outer.Inner.First);
        var moved = outer;
        return sum + moved.Depth;
    }
}
