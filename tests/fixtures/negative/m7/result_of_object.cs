using SafeSharp;

sealed class Node { public int V = 1; }

static class Program
{
    static Result<Node, int> F() => new Err<int>(1);

    static int Main() { return 0; }
}
