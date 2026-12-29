using System;
using static H;

sealed class T
{
    public int V;
    public T? L;
    public T? R;
    public void Deconstruct(out int v, out bool leaf)
    {
        v = V;
        leaf = L is null && R is null;
    }
}

interface I
{
}

sealed class A : I
{
    public int X;
    public (int P, int? Q) Z;
    public void Deconstruct(out int x, out int y)
    {
        x = X;
        y = X * 2;
    }
}

sealed class C : I
{
    public string S = "c";
}

static class U
{
    public static string F(in I i) => i switch
    {
        A (1, _) => "one",
        A (var x, > 9) => "big" + x,
        A { Z: (_, null) } => "nullq",
        A { Z.Q: > 3 } => "q",
        A => "a",
        C { S: "c" } => "c",
        _ => "?"
    };
    public static int G(in T t)
    {
        switch (t)
        {
            case (0, true):
                return 0;
            case (var v, true)when v > 5:
                return v;
            case { L: (var l, _), R: null }:
                return l + 100;
            case { L: { } } a when a.V == 3:
                return 300 + a.V;
            default:
                return -1;
        }
    }
}

static class H
{
    public static int P(int v)
    {
        Console.Write("P" + v + " ");
        return v;
    }

    public static string Q(string s)
    {
        Console.Write("Q" + s + " ");
        return s;
    }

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
        I i = new A
        {
            X = 1
        };
        W(U.F(in i));
        i = new A
        {
            X = 5
        };
        W(U.F(in i));
        i = new A
        {
            X = 2
        };
        W(U.F(in i));
        i = new A
        {
            X = 2,
            Z = (1, 4)
        };
        W(U.F(in i));
        i = new A
        {
            X = 2,
            Z = (1, 2)
        };
        W(U.F(in i));
        i = new C();
        W(U.F(in i));
        i = new C
        {
            S = "k"
        };
        W(U.F(in i));
        var t = new T();
        W(U.G(in t));
        t.V = 7;
        W(U.G(in t));
        t.L = new T
        {
            V = 8
        };
        W(U.G(in t));
        t.R = new T();
        W(U.G(in t));
        t.V = 3;
        W(U.G(in t));
        Console.WriteLine();
    }
}
