using SafeSharp;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

sealed class Holder
{
    public Result<Node, int> Content;
    public Holder(int value) { Content = new Ok<Node>(new Node(value)); }
    public void Reset(int value) { Content = new Err<int>(value); }
}

static class Program
{
    static int Main()
    {
        var holder = new Holder(3);
        Node node = holder.Content.Unwrap();
        holder.Reset(4);
        return node.Value;
    }
}
