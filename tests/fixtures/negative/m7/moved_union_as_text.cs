using System;

sealed class Node { public int Value; }

union Content(Node, int);


static class Program
{
    static int Main()
    {
        Content content = new Node();
        Console.WriteLine($"{content}");
        return 0;
    }
}
