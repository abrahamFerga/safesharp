using SafeSharp;

sealed class Item
{
    public int Number;
}

struct Node
{
    public Item? Item;
    public Shared<Node>? Next;
}

static class Program
{
    static int Main()
    {
        var node = new Node();
        return node.Next == null ? 1 : 2;
    }
}
