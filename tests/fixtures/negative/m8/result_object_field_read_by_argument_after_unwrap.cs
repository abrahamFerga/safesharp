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
    static Result<Node, int> Make(int value)
    {
        if (value < 0) { return new Err<int>(value); }
        return new Ok<Node>(new Node(value));
    }

    static int Two(int a, int b) => a * 100 + b;

    static int Main()
    {
        var holder = new Holder(new Node(3));
        int value = Two(holder.Content.Unwrap().Value, holder.Take().Value);
        holder.Content = Make(1);
        return value;
    }
}
