sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static int Main()
    {
        Content? content = null;
        return content == null ? 0 : 1;
    }
}
