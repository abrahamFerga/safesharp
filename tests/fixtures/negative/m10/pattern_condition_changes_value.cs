sealed class Node
{
    public int Value;
}

static class Program
{
    static bool Change(ref Node node)
    {
        node = new Node { Value = 2 };
        return false;
    }

    static int Main()
    {
        var node = new Node { Value = 1 };
        return node switch
        {
            { Value: 1 } when Change(ref node) => 1,
            { Value: 2 } => 2,
            _ => 3,
        };
    }
}
