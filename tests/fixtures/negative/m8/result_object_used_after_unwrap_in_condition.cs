using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

static class Program
{
    static Result<Node, int> Make(int value)
    {
        if (value < 0) { return new Err<int>(value); }
        return new Ok<Node>(new Node(value));
    }

    static int Main()
    {
        var result = Make(3);
        bool isThree = result.IsOk && result.Unwrap().Value == 3;
        return isThree && result.IsOk ? 1 : 0;
    }
}
