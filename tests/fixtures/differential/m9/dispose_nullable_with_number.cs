using System;

// The first class of the program is no resource. The resource that can be null has a number where a file has its handle.
sealed class Node
{
    public Node? Next;
}

sealed class Keeper : IDisposable
{
    public int A;

    public Keeper(int a)
    {
        A = a;
    }

    public void Dispose()
    {
        Console.WriteLine("end " + A);
    }
}

static class Program
{
    static Keeper? Make(int a) => a > 0 ? new Keeper(a) : null;

    static void Main()
    {
        var node = new Node();
        for (int i = 0; i < 5; i++)
        {
            using (Keeper? keeper = Make(i))
            {
                Console.WriteLine(keeper == null ? "none" : "one");
            }
        }

        Console.WriteLine(node.Next == null);
    }
}
