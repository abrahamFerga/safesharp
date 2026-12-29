using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using static H;

static class U
{
    public static IEnumerable<int> All(IS s, int n)
    {
        for (int i = 0; i < n; i++)
        {
            yield return s.N() + i;
        }
    }

    public static IEnumerable<int> Ext(this IS s)
    {
        yield return s.N();
    }
}

interface IS
{
    [System.Diagnostics.Contracts.Pure]
    int N();
    int Up() => N() + 1;
}

sealed class Sq : IS
{
    public int N() => 3;
}

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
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
        IS s = new Sq();
        foreach (int x in U.All(s, 2))
        {
            W(x);
        }

        foreach (int x in s.Ext())
        {
            W(x);
        }

        W(s.Up());
        Console.WriteLine();
    }
}
