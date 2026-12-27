sealed class Node { public int Value; }

union Maybe<T>(T, bool);

static class Program
{
    static int Main()
    {
        Maybe<Node> maybe = true;
        return maybe is bool ? 1 : 0;
    }
}
