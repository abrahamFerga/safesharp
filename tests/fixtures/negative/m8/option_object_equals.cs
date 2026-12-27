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
        Option<Node> first = new None();
        Option<Node> second = new None();
        return first.Equals(second) ? 1 : 0;
    }
}
