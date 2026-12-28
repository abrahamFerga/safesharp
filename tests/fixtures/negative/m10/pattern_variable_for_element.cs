sealed class Node
{
    public int Value;
}

static class Program
{
    static int First(Node?[] nodes) => nodes is [Node first, ..] ? first.Value : 0;

    static int Main() => First([new Node()]);
}
