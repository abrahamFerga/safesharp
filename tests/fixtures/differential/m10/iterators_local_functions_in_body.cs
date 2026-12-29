using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> G(int n)
    {
        for (int i = 0; i < n; i++)
        {
            yield return i;
        }

        yield return 100;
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
        foreach (int a in U.G(3))
        {
            static int Sq(int v) => v * v;
            static string? Nm(int v) => v == 1 ? null : "v" + v;
            W(Sq(a));
            W(Nm(a) ?? "nul");
            W(Nm(a)?.Length ?? 0);
        }

        static int Sum(IEnumerable<int> s)
        {
            int t = 0;
            foreach (int x in s)
            {
                t += x;
            }

            return t;
        }

        W(Sum(U.G(4)));
        W(Sum((int[])[1, 2]));
        Console.WriteLine();
    }
}
