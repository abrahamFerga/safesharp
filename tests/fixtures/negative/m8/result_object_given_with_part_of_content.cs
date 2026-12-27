using SafeSharp;

sealed class Node
{
    public int Value;
    public Option<Node> Next;
    public Node(int value) { Value = value; Next = new None(); }
}

static class Program
{
    static void Clear(ref Result<Node, int> result, ref Option<Node> next)
    {
        result = new Err<int>(1);
        next = new None();
    }

    static void Main()
    {
        Result<Node, int> result = new Ok<Node>(new Node(3));
        if (result is Ok<Node> ok)
        {
            Clear(ref result, ref ok.Value.Next);
        }
    }
}
