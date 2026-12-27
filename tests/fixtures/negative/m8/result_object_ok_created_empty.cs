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
        var ok = new Ok<Node>();
        return ok.Value == null ? 1 : 0;
    }
}
