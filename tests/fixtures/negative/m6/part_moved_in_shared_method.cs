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

sealed class Box
{
    private Node? _item = new Node();

    public int Detach()
    {
        var item = _item;
        _item = null;
        return item == null ? 0 : item.Value;
    }
}

static class Program
{
    static Node? Make(int value) => value == 0 ? null : new Node { Value = value, Next = new Node(), Items = new int[2] };

    static int Read(in Node node) => node.Value;

    static void Change(ref Node node) { node.Value++; }

    static void Clear(ref Node? node) { node = null; }

    static int Take(Node node) => node.Value;

    static bool Is(bool value) => value;

    static int Both(in Box box, int value) => value;

    static int Main()
    {
        var box = new Box();
        return Both(in box, box.Detach());
    }
}
