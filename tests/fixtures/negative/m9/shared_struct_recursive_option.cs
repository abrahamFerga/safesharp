using SafeSharp;

struct Node
{
    public Shared<Option<Node>>? Next;
}

static class Program
{
    static int Main()
    {
        var node = new Node();
        return node.Next == null ? 1 : 2;
    }
}
