sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static int Main()
    {
        Content content = new Node();
        return content is Node { Value: 0 } ? 1 : 0;
    }
}
