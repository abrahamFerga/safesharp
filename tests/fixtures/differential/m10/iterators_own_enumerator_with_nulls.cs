using System;
using static H;

sealed class Node
{
    public int V;
}

sealed class En
{
    int _i;
    public bool MoveNext() => ++_i < 3;
    public Node? Current => _i == 1 ? null : new Node
    {
        V = _i
    };
}

sealed class Rg
{
    public En GetEnumerator() => new En();
}

static class H
{
    public static void W(int v)
    {
        Console.Write(v + " ");
    }

    public static void W(string? v)
    {
        Console.Write("[" + (v ?? "null") + "] ");
    }

    public static void W(bool v)
    {
        Console.Write(v ? "T " : "F ");
    }
}

static class Program
{
    static void Main()
    {
        foreach (var n in new Rg())
        {
            W(n is var m ? m?.V ?? -1 : 0);
            if (n is { V: var v })
            {
                W(v);
            }
        }

        Console.WriteLine();
    }
}
