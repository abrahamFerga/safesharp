sealed class Node
{
    public int Value;

    public bool Change()
    {
        Value++;
        return false;
    }
}

static class Program
{
    static int Main()
    {
        var node = new Node { Value = 1 };
        switch (node)
        {
            case { Value: 1 } when node.Change():
                return 1;
            case { Value: 2 }:
                return 2;
            default:
                return 3;
        }
    }
}
