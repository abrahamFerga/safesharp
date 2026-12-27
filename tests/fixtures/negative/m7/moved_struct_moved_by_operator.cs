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
    public static bool operator ==(Pair a, Pair b) => a.Number == b.Number;
    public static bool operator !=(Pair a, Pair b) => a.Number != b.Number;
    public void Add(int value) { Number += value; First = new Node(value); }
}

static class Program
{
    static int Use(Pair pair) => pair.Sum();
    static int UseNode(Node? node) => node == null ? 0 : node.Value;
    static int Look(in Pair pair) => pair.Sum();
    static void Change(ref Pair pair) { pair.Add(1); }

    static int Main()
    {
        var a = new Pair(1);
        var b = new Pair(1);
        bool same = a == b;
        return same ? a.Number : 0;
    }
}
