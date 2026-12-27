using SafeSharp;

sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static int Main()
    {
        var locked = new Locked<Content>(new Node());
        return locked == null ? 1 : 0;
    }
}
