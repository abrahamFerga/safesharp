using System;

sealed class Node
{
    public Node? Next;
    public int Value;

    public Node(int value)
    {
        Value = value;
    }
}

sealed class Chain
{
    public Node? Head;
    public Node Last = new Node(1);
    public int Count;

    public Chain(int count)
    {
        ref var link = ref Head;
        ref int written = ref Count;
        if (count == 0)
        {
            return;
        }

        for (int i = 0; i < 10; i++)
        {
            ref var last = ref Last;
            foreach (int step in new int[] { 1, 2 })
            {
                if (i + step > count)
                {
                    last = new Node(i * 10 + step);
                    written = i;
                    return;
                }
            }
        }

        link = new Node(count);
    }
}

static class Program
{
    static void Show(Chain chain)
    {
        Console.WriteLine($"{chain.Head == null} {chain.Last.Value} {chain.Count}");
    }

    static void Main()
    {
        Show(new Chain(0));
        Show(new Chain(1));
        Show(new Chain(5));
        Show(new Chain(20));
    }
}
