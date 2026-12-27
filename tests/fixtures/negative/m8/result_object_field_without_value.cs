using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

sealed class Cell
{
    public Result<Node, int> Content;
}

static class Program
{
    static int Main()
    {
        return new Cell().Content.IsOk ? 1 : 0;
    }
}
