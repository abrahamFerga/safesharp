using System;
using System.Collections.Generic;
using static H;

sealed class L
{
    public int[] D = [1, 2, 3];
    public int Count
    {
        get
        {
            W("c");
            return D.Length;
        }
    }

    public int this[int i]
    {
        get
        {
            W("g" + i);
            return D[i];
        }

        set
        {
            W("s" + i + "=" + value);
            D[i] = value;
        }
    }
}

static class U
{
    public static L F(ref L l)
    {
        W("F");
        return l;
    }

    public static int Grow(List<int> l)
    {
        l.Add(9);
        return 7;
    }
}

static class H
{
    public static int P(int v)
    {
        Console.Write("P" + v + " ");
        return v;
    }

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
        List<int?> o = [1, null, 3];
        o[^2] ??= 5;
        o[^2] ??= 6;
        W(o[1] ?? 0);
        o[^P(1)] = null;
        o[^1] ??= P(4);
        W(o[2] ?? 0);
        List<int> l = [1, 2, 3];
        (l[^1], l[0]) = (l[0], l[^1]);
        W(l[0]);
        W(l[2]);
        (l[^1], int z) = (10, 4);
        W(l[^1] + z);
        foreach (int i in l)
            W(i);
        var c = new L();
        (c[^1], c[^P(2)]) = (P(5), P(6));
        W(c.D[2]);
        W(c.D[1]);
        (c[0], c[^3]) = (c[^3] + 1, c[0]);
        W(c.D[0]);
        List<(int, string)> t = [(1, "a"), (2, "b")];
        (t[^1], t[0]) = (t[0], t[^1]);
        W(t[0].Item2);
        W(t[1].Item2);
        t[^1] = (4, "q");
        W(t[1].Item2);
        Console.WriteLine();
    }
}
