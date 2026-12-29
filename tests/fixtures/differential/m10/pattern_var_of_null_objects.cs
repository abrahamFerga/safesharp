using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using static H;

sealed class Nd
{
    public int V;
    public Nd? N;
}

interface I
{
    [Pure]
    int Ar();
}

sealed class Sq : I
{
    public int S;
    public int Ar() => S;
}

static class U
{
    public static Nd? Mk(int v) => v == 0 ? null : new Nd
    {
        V = v
    };
    public static Nd? Same(Nd? n) => n is var m ? m : null;
    public static Nd? Sw(Nd? n)
    {
        switch (n)
        {
            case var m:
                return m;
        }
    }

    public static int Eat(Nd? n) => n?.V ?? -1;
    public static int Rd(in Nd? n) => n is var m && m is { V: > 2 } ? m.V : -2;
    public static bool Nl(in Nd? n) => n is var m && m is null;
    public static int Ar(in int[]? a) => a is var b && b != null ? b.Length : -3;
    public static int Li(in List<int>? a) => a is var b && b is not null ? b.Count : -3;
    public static int If(in I? i) => i is var j && j != null ? j.Ar() : -4;
    public static I? Ig(I? i) => i is var j ? j : null;
    public static int[]? Ag(int[]? a) => a is var b ? b : null;
    public static List<int>? Lg(List<int>? a)
    {
        if (a is var b)
            return b;
        return null;
    }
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
        W(U.Same(null)is null);
        W(U.Same(U.Mk(3))?.V ?? 0);
        W(U.Sw(null)is null);
        W(U.Sw(U.Mk(4))?.V ?? 0);
        if (U.Mk(0)is var m)
            W(U.Eat(m));
        if (U.Mk(5)is var m2)
            W(U.Eat(m2));
        Nd? x = null;
        W(U.Rd(in x));
        W(U.Nl(in x));
        x = U.Mk(7);
        W(U.Rd(in x));
        W(U.Nl(in x));
        int[]? a = null;
        W(U.Ar(in a));
        a = [1, 2];
        W(U.Ar(in a));
        List<int>? l = null;
        W(U.Li(in l));
        l = [1];
        W(U.Li(in l));
        I? i = null;
        W(U.If(in i));
        i = new Sq
        {
            S = 9
        };
        W(U.If(in i));
        W(U.Ig(null)is null);
        W(U.Ig(new Sq { S = 2 })?.Ar() ?? 0);
        W(U.Ag(null)is null);
        W(U.Ag([1, 2, 3])?.Length ?? 0);
        W(U.Lg(null)?.Count ?? -5);
        W(U.Lg([4])?.Count ?? -5);
        Console.WriteLine();
    }
}
