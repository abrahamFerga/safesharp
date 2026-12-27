using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

sealed class Cell
{
    public Ok<Node> Content;
}

static class Program
{
    static int Main()
    {
        return new Cell().Content.Value == null ? 1 : 0;
    }
}
