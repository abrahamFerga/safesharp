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

sealed class Pair { public Pair? Left; public Pair? Right; }

static class Program
{
    static Node? Make(int value) => value == 0 ? null : new Node { Value = value, Next = new Node(), Items = new int[2] };

    static int Read(in Node node) => node.Value;

    static void Change(ref Node node) { node.Value++; }

    static void Clear(ref Node? node) { node = null; }

    static int Take(Node node) => node.Value;

    static bool Is(bool value) => value;

    static void Broken(ref Pair pair)
    {
        ref Pair? part = ref pair.Left;
        if (part != null)
        {
            var left = part.Left;
            part = ref part.Right;
            if (part != null)
            {
                part.Left = left;
            }
        }
    }

    static int Main()
    {
        var list = Make(1);
        return list == null ? 1 : 0;
    }
}
