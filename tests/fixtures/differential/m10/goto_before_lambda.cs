using System;
using static H;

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
        int n = P(1);
        if (n == 1)
            goto a;
        Func<int> f = () => n;
        W(f());
        a:
            W(n);
        int q = 2;
        {
            goto b;
        }

        b:
            q = 3;
        Func<int> g = () => q;
        W(g());
        Console.WriteLine();
    }
}
