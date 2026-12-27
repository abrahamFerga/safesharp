using System;
using SafeSharp;

sealed class Node
{
    public int Value;
    public Node? Next;
    public Node(int value, Node? next = null) { Value = value; Next = next; }
}

static class Program
{
    static void Main()
    {
        Result<int[], Node> result = new Ok<int[]>(new int[2]);
        if (result is Ok<int[]> ok)
        {
            Console.WriteLine(ok.Value[1]);
            ok.Value[2] = 1;
        }
    }
}
