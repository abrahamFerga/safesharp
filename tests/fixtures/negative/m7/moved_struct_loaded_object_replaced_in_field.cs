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

sealed class Shelf { public Pair Pair = new Pair(1); }

static class Program
{
    static int Use(Pair pair) => pair.Sum();
    static int UseNode(Node? node) => node == null ? 0 : node.Value;
    static int Look(in Pair pair) => pair.Sum();
    static void Change(ref Pair pair) { pair.Add(1); }

    static int Replace(ref Shelf shelf) { shelf = new Shelf(); return 7; }

    static int Main()
    {
        var shelf = new Shelf();
        shelf.Pair.First!.Value = Replace(ref shelf);
        return shelf.Pair.First!.Value;
    }
}
