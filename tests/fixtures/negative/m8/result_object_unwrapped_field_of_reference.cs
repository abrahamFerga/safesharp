using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

sealed class Holder
{
    public Result<Node, int> Content;
    public Holder(Node node) { Content = new Ok<Node>(node); }
    public int Reset() { Content = new Err<int>(5); return 1; }

    public Node Take()
    {
        Node node = Content.Unwrap();
        Content = new Err<int>(1);
        return node;
    }
}

static class Program
{
    static int Take(ref Holder holder) => holder.Content.Unwrap().Value;

    static int Main()
    {
        var holder = new Holder(new Node(3));
        return Take(ref holder) + (holder.Content.IsOk ? 1 : 0);
    }
}
