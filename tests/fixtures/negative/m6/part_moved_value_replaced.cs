sealed class Node
{
    public int Value;
    public Node? Next;
    public int[]? Items;

    public int Get() => Value;
}

sealed class Holder
{
    public Node Item = new Node();
    public Node? Maybe;
}

static class Program
{
    static Node? Make(int value) => value == 0 ? null : new Node { Value = value, Next = new Node(), Items = new int[2] };

    static int Read(in Node node) => node.Value;

    static void Change(ref Node node) { node.Value++; }

    static void Clear(ref Node? node) { node = null; }

    static int Take(Node node) => node.Value;

    static bool Is(bool value) => value;

    static int Main()
    {
        var node = new Node { Next = new Node() };
        var next = node.Next;
        next = null;
        if (next == null)
        {
            return node.Next == null ? 1 : 0;
        }

        return 0;
    }
}
