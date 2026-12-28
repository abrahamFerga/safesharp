sealed class Node
{
    public int Value;
}

static class Program
{
    static int Take(Node node) => node.Value;

    static int Value(this Node node) => Take(node);

    static int Main() => new Node().Value();
}
