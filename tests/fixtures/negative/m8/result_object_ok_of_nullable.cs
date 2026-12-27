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
        Node? node = Find(1);
        Result<Node, int> result = new Ok<Node>(node);
        return result.IsOk ? 1 : 0;
    }
}
