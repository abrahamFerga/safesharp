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

sealed class Shelf 
{
    public Pair Pair = new Pair(1);
    public int Replace() { Pair = new Pair(5); return 7; }
    public int Run()
    {
        Pair.First!.Value = Replace();
        return Pair.First!.Value;
    }
}

static class Program
{
    static int Use(Pair pair) => pair.Sum();
    static int UseNode(Node? node) => node == null ? 0 : node.Value;
    static int Look(in Pair pair) => pair.Sum();
    static void Change(ref Pair pair) { pair.Add(1); }

    static int Main()
    {
        var shelf = new Shelf();
        return shelf.Run();
    }
}
