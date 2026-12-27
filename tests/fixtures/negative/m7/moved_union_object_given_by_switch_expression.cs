sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static Node? Find(Content content) => content switch { Node node => node, _ => null };

    static int Main()
    {
        return Find(new Node()) == null ? 1 : 0;
    }
}
