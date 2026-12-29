using System;
using System.Collections.Generic;
using static H;

interface IS
{
    int N();
    IEnumerable<int> All()
    {
        yield return N();
    }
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
        foreach (int x in s.All())
        {
            W(x);
        }

        Console.WriteLine();
    }
}
