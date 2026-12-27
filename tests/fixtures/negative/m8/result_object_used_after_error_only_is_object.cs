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
        Result<int, Node> first = new Ok<int>(3);
        var second = first;
        return second.IsOk && first.IsOk ? 1 : 0;
    }
}
