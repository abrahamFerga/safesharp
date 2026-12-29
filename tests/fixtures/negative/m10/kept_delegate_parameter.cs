using System;
using static H;

sealed class D(Func<int, int> f)
{
    public int R() => f(3);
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
        W(new D(x => x).R());
        Console.WriteLine();
    }
}
