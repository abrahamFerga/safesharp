using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int?> G()
    {
        yield return 1;
        yield return null;
    }

    public static int Run(Func<int, int> f) => f(2) + f(3);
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
        W(U.Run(v =>
        {
            int t = 0;
            foreach (int? x in U.G())
            {
                t += x is { } y ? y * v : x ?? 100;
            }

            return t;
        }));
        Console.WriteLine();
    }
}
