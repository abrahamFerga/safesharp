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

    public static T Id<T>(T v) => v;
    public static int Two(Func<int, int> f, Func<int, int> g) => f(g(3));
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
        static T Same<T>(T v) => v;
        static int Inc(int v) => v + 1;
        static int Rec(int v) => v <= 0 ? 0 : v + U.Do(1, x => Rec(v - 1));
        W(U.Do(3, Same));
        W(U.Do(3, Same<int>));
        W(U.Two(Inc, U.Id));
        W(Rec(4));
        static int Both(Func<int, int> f, int v) => f(v) + Loop(f, v);
        static int Loop(Func<int, int> f, int v) => v == 0 ? 0 : f(v) + Loop(f, v - 1);
        W(Both(Inc, 3));
        int k = 5;
        W(Both(x => x * k, 2));
        Func<int, int> h = Inc;
        W(Both(h, 1));
        static (int, int? ) Pair(int v) => (v, null);
        var(a, b) = Pair(3);
        W(a);
        W(b is null);
        Console.WriteLine();
    }
}
