sealed class Node
{
    public int Value;
}

static class Program
{
    static Node Choose(Node? node)
    {
        switch (node)
        {
            case Node some when some.Value > 1:
                return some;
            default:
                return new Node();
        }
    }

    static int Main() => Choose(new Node()).Value;
}
