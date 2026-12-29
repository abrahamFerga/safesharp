using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> G(int n)
    {
        for (int i = 0; i < n; i++)
        {
            yield return i;
        }
    }
}

interface IS
{
    int N();
    int Sum()
    {
        int t = 0;
        foreach (int x in U.G(N()))
        {
            t += x is> 1 and var b ? b * 10 : N();
        }

        return t;
    }
}

sealed class Sq : IS
{
    public int N() => 3;
}

sealed class Tr : IS
{
    public int N() => 4;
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
        W(s.Sum());
        IS t = new Tr();
        W(t.Sum());
        Console.WriteLine();
    }
}
