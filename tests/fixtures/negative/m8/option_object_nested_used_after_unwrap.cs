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
        Option<Node> inner = new Some<Node>(new Node(3));
        Option<Option<Node>> outer = new Some<Option<Node>>(inner);
        return outer.Unwrap().IsSome && outer.IsSome ? 1 : 0;
    }
}
