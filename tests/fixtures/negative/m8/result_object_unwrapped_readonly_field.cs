using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

sealed class Cell
{
    private readonly Result<Node, int> _content;
    public Cell(Node node) { _content = new Ok<Node>(node); }
    public Node Take() => _content.Unwrap();
}

static class Program
{
    static int Main()
    {
        return new Cell(new Node(3)).Take().Value;
    }
}
