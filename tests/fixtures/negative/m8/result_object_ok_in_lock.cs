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
        var locked = new Locked<Ok<Node>>(new Ok<Node>(new Node(1)));
        return locked == null ? 1 : 0;
    }
}
