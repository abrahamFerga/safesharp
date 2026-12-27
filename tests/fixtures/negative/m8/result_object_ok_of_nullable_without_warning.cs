using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

static class Program
{
    static Node? Find(int value) => value == 0 ? null : new Node(value);

    static int Main()
    {
        Result<Node, int> result = new Ok<Node>(Find(0)!);
        return result.IsOk ? 1 : 0;
    }
}
