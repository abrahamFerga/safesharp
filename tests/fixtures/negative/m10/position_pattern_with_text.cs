using System;
using static H;

sealed class A
{
    public int V;
    public void Deconstruct(out int a, out string b)
    {
        a = V;
        b = "x";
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
        var a = new A();
        W(a is (0, "x"));
        Console.WriteLine();
    }
}
