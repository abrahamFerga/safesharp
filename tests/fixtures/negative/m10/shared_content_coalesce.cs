using System;
using SafeSharp;
using static H;

sealed class Nd
{
    public int V;
    public Nd? N;
    public string? S;
    public int? K;
}

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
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
        s.Value.S ??= "a";
        s.Value.K ??= 3;
        s.Value.N ??= new Nd();
        (s.Value.V, _) = (3, 4);
        W(s.Value.V);
        Console.WriteLine();
    }
}
