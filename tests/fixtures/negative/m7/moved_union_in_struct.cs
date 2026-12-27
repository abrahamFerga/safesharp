sealed class Node { public int Value; }

union Content(Node, int);

struct Slot
{
    public Content Content;
    public int Count;
}

static class Program
{
    static int Main()
    {
        return 0;
    }
}
