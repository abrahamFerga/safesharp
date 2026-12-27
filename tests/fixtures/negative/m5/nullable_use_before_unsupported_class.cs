static class Program
{
    static int Look(in Node? node) => node == null ? 0 : node.Value;

    static int Main() => 0;
}

class Node
{
    public int Value = 1;
}
