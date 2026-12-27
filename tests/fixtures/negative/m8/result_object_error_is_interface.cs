using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

interface INamed { int Id(); }

static class Program
{
    static Result<Node, INamed> Find() => new Ok<Node>(new Node(1));

    static int Main()
    {
        return Find().IsOk ? 1 : 0;
    }
}
