using System;
using SafeSharp;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using static H;

interface I
{
    [Pure]
    int Ar();
}

sealed class Sq : I
{
    public int S;
    public int Ar() => S;
}

sealed class Nd
{
    public int V;
    public Nd? N;
}

static class U
{
    public static int Rd(this Nd n) => n.V;
    public static int Do(Func<int> f) => f();
    public static int Sq2(this Sq s) => s.S + 1;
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
        var s = new Shared<Nd>(new Nd { V = 1, N = new Nd { V = 5 } });
        if (s.Value is { V: 1 } o)
        {
            W(o.V);
            W(o.Rd());
        }

        if (s.Value.N is { } p)
        {
            W(p.V);
        }

        W(s.Value.Rd());
        W(s?.Value.Rd() ?? 0);
        W(s?.Value.N?.V ?? 0);
        W(U.Do(() => s?.Value.N?.V ?? 3));
        var i = new Shared<I>(new Sq { S = 4 });
        if (i.Value is Sq q)
        {
            W(q.S);
            W(q.Ar());
            W(q.Sq2());
        }

        foreach (var x in new Shared<List<Nd>>([new Nd { V = 3 }]).Value)
            W(x.Rd());
        Console.WriteLine();
    }
}
