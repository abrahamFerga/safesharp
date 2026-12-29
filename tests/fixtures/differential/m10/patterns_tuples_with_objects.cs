using System;
using static H;

sealed class A
{
    public int V;
    public string S = "s";
}

static class U
{
    public static (A? , int) Mk(int v) => (v == 0 ? null : new A { V = v }, v);
    public static int K((A? A, int N) t) => t is ({ V: > 3 }, _) ? 1 : t is (null, _) ? 2 : t is ({ S.Length: 1 }, 3) ? 3 : 4;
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
        W(U.K(U.Mk(5)));
        W(U.K(U.Mk(0)));
        W(U.K(U.Mk(3)));
        W(U.K(U.Mk(2)));
        W(U.Mk(4) switch
        {
            (null, _) => 0,
            ({ V: var v }, var n) => v * n
        });
        A a = new A
        {
            V = 9
        };
        W((a.V, a.S)is (9, "s"));
        W(a.V);
        (A, int) t = (new A(), 1);
        switch (t)
        {
            case ({ V: 0 }, 1):
                W("z");
                break;
            default:
                W("d");
                break;
        }

        t.Item1.V = 2;
        W(t is ({ V: 2 }, _));
        Console.WriteLine();
    }
}
