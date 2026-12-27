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
        Result<Node?, int> first = new Ok<Node?>(null);
        Result<Node, int> second = first!;
        return second.IsOk ? 1 : 0;
    }
}
