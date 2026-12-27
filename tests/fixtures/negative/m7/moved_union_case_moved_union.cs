sealed class Node { public int Value; }

union Content(Node, int);

union Outer(Content, bool);

static class Program
{
    static int Main()
    {
        return 0;
    }
}
