using System;
using SafeSharp;
using static H;

sealed class Nd
{
    public int V;
    public string? S;
}

static class U
{
    public static bool Ch(int v)
    {
        W(v);
        return v > 1;
    }

    public static int A(Shared<Nd> s) => s switch
    {
        { Value.V: var v }when Ch(v) => v,
        { Value.S: { } t }when Ch(t.Length) => 5,
        _ => 6
    };
    public static int B(Shared<Nd>? s)
    {
        switch (s)
        {
            case { Value.V: 1 }when Ch(1):
                return 1;
            case null when Ch(3):
                return 2;
            case { } x when Ch(x.Value.V):
                return x.Value.V;
            case var y:
                return y == null ? 3 : 4;
        }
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
        W(U.A(new Shared<Nd>(new Nd { V = 4 })));
        W(U.A(new Shared<Nd>(new Nd { S = "abc" })));
        W(U.A(new Shared<Nd>(new Nd())));
        W(U.B(null));
        W(U.B(new Shared<Nd>(new Nd { V = 1 })));
        W(U.B(new Shared<Nd>(new Nd { V = 8 })));
        Console.WriteLine();
    }
}
