using System;
using static H;

union Nw(Sq8, int);
sealed class Sq8
{
    public int S;
}

static class U
{
    public static int A(Nw u) => u is Sq8 and var c ? c.S : 0;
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
        W(U.A(new Sq8 { S = 3 }));
        Console.WriteLine();
    }
}
