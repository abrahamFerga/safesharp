using SafeSharp;

sealed class Item
{
    public int Number;
}

struct Node
{
    public Shared<Node> Next;

    public Node(Shared<Node> next)
    {
        Next = next;
    }
}

static class Program
{
    static int Main()
    {

        return 0;
    }
}
