sealed class Node { public int Value; }

struct Cell<T>
{
    public T? Value;
    public int Count;
}

static class Program
{
    static int Main()
    {
        var cell = new Cell<int> { Count = 1 };
        return cell.Count;
    }
}
