sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static int Main()
    {
        Content content = new Node();
        return content is null ? 1 : 0;
    }
}
