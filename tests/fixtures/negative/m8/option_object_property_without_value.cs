using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

sealed class Cell
{
    public Option<Node> Content { get; set; }
}

static class Program
{
    static int Main()
    {
        return new Cell().Content.IsSome ? 1 : 0;
    }
}
