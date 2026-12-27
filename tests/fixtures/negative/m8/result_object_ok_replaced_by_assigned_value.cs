using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

static class Program
{
    static int Replace(ref Ok<Node> ok) { ok = new Ok<Node>(new Node(100)); return 7; }

    static int Main()
    {
        var ok = new Ok<Node>(new Node(1));
        ok.Value.Value = Replace(ref ok);
        return ok.Value.Value;
    }
}
