using System;
using SafeSharp;
using static H;

sealed class Nd
{
    public int V;
    public Shared<Nd>? L;
}

static class U
{
    public static Shared<Nd>? A(Shared<Nd>? n) => n is { Value.L: var l } ? l : null;
    public static Shared<Nd> B(Shared<Nd>? n, Shared<Nd> o) => n is { } x ? x : o;
    public static Shared<Nd>? C((int, Shared<Nd>? ) t) => t is (_, var s) ? s : null;
    public static Shared<Nd>? D(Shared<Nd>? n) => n is var x && x != null ? x : null;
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
        var a = new Shared<Nd>(new Nd { V = 1 });
        var b = new Shared<Nd>(new Nd { V = 2, L = a });
        W(U.A(b) == a);
        W(U.A(a)is null);
        W(U.B(null, a) == a);
        W(U.B(b, a) == b);
        W(U.C((1, b)) == b);
        W(U.C((1, null))is null);
        W(U.D(b) == b);
        Shared<Nd>? c = b;
        if (c is { } y)
        {
            W(y.Value.V);
        }

        if (c is not { } z)
        {
            W("no");
        }
        else
        {
            W(z.Value.V);
        }

        switch (c)
        {
            case null:
                W(0);
                break;
            case { Value.V: 2 } w:
                W(w == b);
                break;
            default:
                W(9);
                break;
        }

        Console.WriteLine();
    }
}
