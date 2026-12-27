using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

static class Program
{
    static int Use(Node node) => node.Value;

    static int Main()
    {
        Option<Node> option = new Some<Node>(new Node(3));
        ref readonly Option<Node> reference = ref option;
        return Use(reference.Unwrap());
    }
}
