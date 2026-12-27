sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static int Main()
    {
        var contents = new Content[2];
        return contents.Length;
    }
}
