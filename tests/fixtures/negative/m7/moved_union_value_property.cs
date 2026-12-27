sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static int Main()
    {
        Content content = new Node();
        _ = content.Value;
        return 0;
    }
}
