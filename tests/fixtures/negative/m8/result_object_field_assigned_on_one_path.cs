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

    public Cell(bool full)
    {
        if (full) { Content = new Ok<Node>(new Node(1)); }
    }
}

static class Program
{
    static int Main()
    {
        return new Cell(false).Content.IsOk ? 1 : 0;
    }
}
