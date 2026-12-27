sealed class Node { public int Value; }

struct Slot
{
    public Node Content;
    public int Count;
}

static class Program
{
    static int Main()
    {
        Slot slot = default;
        return slot.Count;
    }
}
