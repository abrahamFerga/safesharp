using System;
using static H;

static class U
{
    public static int Do(int n, Func<int, int> f)
    {
        int s = 0;
        for (int i = 0; i < n; i++)
            s += f(i);
        return s;
    }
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

    public static N M(int v)
    {
        Console.Write("M" + v + " ");
        return new N
        {
            V = v,
            S = "s" + v
        };
    }
}

static class Program
{
    static void Main()
    {
        int k = 2;
        for (int i = 0; i < 4; i++)
        {
            string t = "t" + i;
            Func<int, int> f = x => x * k + t.Length;
            if (i == 1)
                goto next;
            if (i == 3)
                goto done;
            W(f(i));
            next:
                k++;
        }

        done:
            W(k);
        {
            Func<int, int> g = x => x + k;
            if (g(1) > 100)
                goto end;
            k = 50;
        }

        end:
            W(k);
        var(a, b) = (1, "z");
        if (a == 1)
            goto skip;
        (a, b) = (5, "y");
        skip:
            W(a);
        W(b);
        (a, b) = (b.Length, "q" + a);
        W(b);
        foreach (var(h, s)in ((int, string)[])[(1, "a"), (2, "b"), (3, "c")])
        {
            if (h == 2)
                goto cont;
            if (h == 3)
                goto stop;
            W(s);
            cont:
                W(h);
        }

        stop:
            W("e");
        W(U.Do(2, x =>
        {
            var n = M(x);
            if (x == 0)
                goto o;
            W(n.S);
            o:
                return x;
        }));
        Console.WriteLine();
    }
}
