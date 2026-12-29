using System;
using static H;

sealed class B
{
    public int V;
}

static class X
{
    public static int Own(this B b) => b.V;
    public static int Do(this int x, Func<B, int> f) => f(new B()) + x;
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
        W(3.Do(X.Own));
        Console.WriteLine();
    }
}
