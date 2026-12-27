using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value) { Value = value; }
}

static class Program
{
    static int Main()
    {
        var array = new Ok<Node>[2];
        return array[0].Value == null ? 1 : 0;
    }
}
