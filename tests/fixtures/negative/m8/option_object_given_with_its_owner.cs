using SafeSharp;

sealed class Node
{
    public int Value;
    public Option<Node> Next;
    public Node(int value) { Value = value; Next = new None(); }
}

static class Program
{
    static int Clear(ref Node owner, ref int value)
    {
        owner.Next = new None();
        value = 5;
        return value;
    }

    static int Main()
    {
        var node = new Node(1);
        node.Next = new Some<Node>(new Node(2));
        return node.Next is Some<Node> next ? Clear(ref node, ref next.Value.Value) : 0;
    }
}
