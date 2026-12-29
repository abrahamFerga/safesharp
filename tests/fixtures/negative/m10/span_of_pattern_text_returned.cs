using System;
using static H;

sealed class C
{
    public string? T;
}

static class X
{
    public static ReadOnlySpan<char> F(C c)
    {
        if (c.T is { } o)
            return o;
        return "n";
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
        W(X.F(new C()).Length);
        Console.WriteLine();
    }
}
