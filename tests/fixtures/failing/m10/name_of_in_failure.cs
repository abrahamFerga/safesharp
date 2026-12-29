using System;
using static H;

static class U
{
    public static int F(string? s)
    {
        if (s == null)
            throw new ArgumentNullException(nameof(s));
        return s.Length;
    }

    public static int G(int count) => count < 0 ? throw new ArgumentOutOfRangeException(nameof(count)) : count;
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
        W(U.F("ab"));
        W(U.G(3));
        W(U.F(null));
        Console.WriteLine();
    }
}
