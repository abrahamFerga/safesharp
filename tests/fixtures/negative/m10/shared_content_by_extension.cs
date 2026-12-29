using System;
using SafeSharp;
using static H;

sealed class Nd
{
    public int V;
}

static class U
{
    public static void Grow(this Nd n) => n.V++;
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
        var s = new Shared<Nd>(new Nd());
        s.Value.Grow();
        s?.Value.Grow();
        W(s?.Value.V ?? 0);
        Console.WriteLine();
    }
}
