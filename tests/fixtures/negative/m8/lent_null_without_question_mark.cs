sealed class Node
{
    public int Value;

    public Node Get(bool b)
    {
        if (b) return this;
        return null!;
    }
}

static class Program
{
    static int Main()
    {
        var n = new Node();
        return n.Get(true).Value;
    }
}
