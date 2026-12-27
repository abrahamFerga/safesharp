using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

sealed class Cell<T>
{
    private Result<T, string> _content;
    public Cell() { _content = new Err<string>("empty"); }
    public bool IsFull => _content.IsOk;
}

static class Program
{
    static int Main()
    {
        return new Cell<Node>().IsFull ? 1 : 0;
    }
}
