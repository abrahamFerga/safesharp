using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        Option<Node>? option = null;
        return option == null ? 1 : 0;
    }
}
