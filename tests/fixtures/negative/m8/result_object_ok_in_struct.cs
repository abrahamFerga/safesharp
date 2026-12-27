using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

struct Cell
{
    public Ok<Node> Content;
}

static class Program
{
    static int Main()
    {
        var cell = new Cell();
        return cell.Content.Value == null ? 1 : 0;
    }
}
