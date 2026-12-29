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
        int k = 10;
        int c = 0;
        W(U.Do(3, i =>
        {
            int Sq(int x)
            {
                return x * x;
            }

            return Sq(i) + k;
        }));
        static int Tr(int x) => x * 3;
        W(U.Do(3, Tr));
        W(U.Do(3, i => Tr(i) + 1));
        Func<int, int> g = Tr;
        W(g(5));
        W(Outer(4));
        W(Apply(7, x => x + k));
        Apply2(x => c += x);
        W(c);
        W(Gen<int>(3, x => x + 1));
        static int Outer(int n)
        {
            int z = 2;
            int r = U.Do(n, i => i * z);
            z = 100;
            return r + z + Inner(z, y => y + z);
            static int Inner(int a, Func<int, int> h) => h(a) + h(1);
        }

        static int Apply(int v, Func<int, int> f)
        {
            int Again(int q) => q + 1;
            return f(v) + Again(v) + f(1);
        }

        static void Apply2(Action<int> f)
        {
            f(5);
            f(6);
        }

        static T Gen<T>(T v, Func<T, T> f) => f(v);
        Console.WriteLine();
    }
}
