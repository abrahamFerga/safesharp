using SafeSharp;

sealed class Node
{
    public int Value;
    public Node(int value) { Value = value; }
}

static class Program
{
    static void Make(int value, out Result<Node?, int> result)
    {
        result = value < 0 ? new Err<int>(value) : new Ok<Node?>(null);
    }

    static int Main()
    {
        Result<Node, int> result;
        Make(3, out result);
        return result.IsOk ? 0 : 1;
    }
}
