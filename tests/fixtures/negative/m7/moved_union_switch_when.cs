sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static int Main()
    {
        Content content = new Node();
        switch (content)
        {
            case Node node when node.Value > 0:
                return 1;
            default:
                return 0;
        }
    }
}
