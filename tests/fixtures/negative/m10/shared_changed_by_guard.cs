using System;
using SafeSharp;
using static H;

sealed class Nd
{
    public int V;
}

static class U
{
    public static bool Ch(ref Shared<Nd> s)
    {
        s = new Shared<Nd>(new Nd { V = 9 });
        return false;
    }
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
        var s = new Shared<Nd>(new Nd { V = 1 });
        switch (s)
        {
            case { Value.V: 1 }when U.Ch(ref s):
                W("a");
                break;
            case { Value.V: 1 }:
                W("old");
                break;
            default:
                W("new");
                break;
        }

        Console.WriteLine();
    }
}
