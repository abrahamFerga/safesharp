using System;
using static H;

static class U
{
    public static int Do(Func<int, int> f) => f(3);
}

struct S4
{
    public int V = U.Do(x =>
    {
        return L(x);
        static int L(int v) => v * 4;
    });
    public S4()
    {
    }
}

sealed class C4
{
    public int V = U.Do(x =>
    {
        int L(int v) => v * 2;
        return L(x) + L(1);
    });
    public int Q { get; } = U.Do(x =>
    {
        static int L(int v) => v < 2 ? 1 : v * L(v - 1);
        return L(x);
    });

    public int Z;
    public C4()
    {
        Z = 1;
    }

    public C4(int z)
    {
        Z = z;
    }
}

sealed class D4(int k)
{
    public int V = U.Do(x =>
    {
        int L(int v) => U.Do(y =>
        {
            static int M(int m) => m + 1;
            return M(y);
        }) + v;
        return L(x) + k;
    });
}

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
}

static class H
{
    public static string Q(string s)
    {
        Console.Write("Q" + s + " ");
        return s;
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
        W(new C4().V);
        W(new C4(5).Q);
        W(new D4(10).V);
        W(new S4().V);
        Console.WriteLine();
    }
}
