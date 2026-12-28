sealed class Node
{
    public Node? Next;
}

static class Program
{
    static bool IsEnd(this Node? node) => node is null;

    static void Main()
    {
        System.Console.WriteLine(new Node().Next.IsEnd());
    }
}
