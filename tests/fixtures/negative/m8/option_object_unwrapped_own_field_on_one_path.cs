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

    public Node Take(bool clear)
    {
        Node node = _content.Unwrap();
        if (clear) { _content = new None(); }
        return node;
    }
}

static class Program
{
    static int Main()
    {
        return new Cell(new Node(3)).Take(true).Value;
    }
}
