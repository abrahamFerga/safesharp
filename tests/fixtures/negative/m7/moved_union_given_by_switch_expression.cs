sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static Content Make(int i) => i switch { 0 => new Content(1), _ => new Content(new Node()) };

    static int Main()
    {
        return Make(0) is Node ? 1 : 0;
    }
}
