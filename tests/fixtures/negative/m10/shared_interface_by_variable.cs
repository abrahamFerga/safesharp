using System;
using SafeSharp;
using System.Diagnostics.Contracts;
using static H;

interface I
{
    [Pure]
    int Ar();
    void Gr();
}

sealed class Sq : I
{
    public int S;
    public int Ar() => S;
    public void Gr()
    {
        S++;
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
        var s = new Shared<I>(new Sq());
        if (s.Value is Sq q)
        {
            W(q.Ar());
            q.Gr();
        }

        W(s.Value.Ar());
        Console.WriteLine();
    }
}
