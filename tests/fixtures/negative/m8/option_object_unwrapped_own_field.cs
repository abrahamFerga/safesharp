using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

sealed class Cell
{
    private Option<Node> _content;
    public Cell(Node node) { _content = new Some<Node>(node); }
    public Node Take() => _content.Unwrap();
}

static class Program
{
    static int Main()
    {
        return new Cell(new Node(3)).Take().Value;
    }
}
