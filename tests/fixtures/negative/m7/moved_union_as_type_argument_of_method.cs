sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static T Same<T>(T value) => value;

    static int Main()
    {
        Content content = new Node();
        return Same(content) is Node ? 1 : 0;
    }
}
