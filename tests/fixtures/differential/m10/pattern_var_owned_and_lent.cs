using System;
using System.Collections.Generic;
using static H;

sealed class Nd
{
    public int V;
    public Nd? N;
}

static class U
{
    public static Nd? Mk(int v) => v == 0 ? null : new Nd
    {
        V = v
    };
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
        Nd? a = U.Mk(0);
        if (a is var m)
        {
            W(m == null);
            m = U.Mk(3);
            W(m?.V ?? 0);
        }

        Nd? b = U.Mk(1);
        if (b is var c && c != null)
        {
            c.V = 9;
        }

        W(b?.V ?? 0);
        for (int i = 0; i < 3; i++)
        {
            if (U.Mk(i)is var q)
                W(q?.V ?? -1);
        }

        while (U.Mk(0)is var w && w != null)
        {
            W(w.V);
        }

        var arr = new Nd? [2];
        arr[1] = U.Mk(2);
        foreach (int i in new int[]
        {
            0,
            1
        }

        )
        {
            if (arr[i] is var e && e != null)
                W(e.V);
            else
                W("nn");
        }

        var li = new List<Nd?>();
        li.Add(null);
        li.Add(U.Mk(8));
        for (int i = 0; i < 2; i++)
            W(li[i] is var g ? g?.V ?? -2 : 0);
        Console.WriteLine();
    }
}
