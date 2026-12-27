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
        var option = default(Option<Node>);
        return option.IsSome ? 1 : 0;
    }
}
