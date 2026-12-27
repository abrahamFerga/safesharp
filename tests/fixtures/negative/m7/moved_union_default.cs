sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static int Main()
    {
        Content content = default(Content);
        return content is Node ? 1 : 0;
    }
}
