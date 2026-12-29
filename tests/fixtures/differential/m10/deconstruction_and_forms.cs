using System;
using System.Collections.Generic;
using static H;

sealed class A
{
    public int V;
    public string S = "s";
    public A? N;
    public int? O;
}

static class U
{
    public static int Do(Func<int> f) => f();
    public static (int, string) P2(int v) => (v, "p" + v);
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
        int[] r = [1, 2, 3];
        (r[0], r[^1]) = (r[^1], r[0]);
        W(r[0]);
        W(r[2]);
        string t = "abc";
        (string h, string rest) = (t[..1], t[1..]);
        W(h);
        W(rest);
        A? a = new A
        {
            V = 4
        };
        var(x, y) = (a?.V, a?.S);
        W(x ?? 0);
        W(y);
        A? n = null;
        (x, y) = (n?.V, n?.S ?? "none");
        W(x is null);
        W(y);
        (int? k, var z) = U.P2(3);
        W(k.Value);
        W(z);
        var m = U.Do(() =>
        {
            var(p, q) = U.P2(5);
            return q.Length + p;
        });
        W(m);
        static (int A, int B) L(int v) => (v, v * 2);
        var(c, d) = L(4);
        W(c + d);
        if (L(3)is (3, > 5))
            W("yes");
        List<(int, int)> l = [L(1), L(2)];
        foreach (var(i, j)in l)
            W(i * j);
        Console.WriteLine();
    }
}
