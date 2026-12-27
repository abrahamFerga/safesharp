sealed class Node { public int Value; }

union Content(Node, int);

sealed class Cell<T>
{
    public T Value;
    public Cell(T value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var cell = new Cell<Content>(new Node());
        return cell.Value is Node ? 1 : 0;
    }
}
