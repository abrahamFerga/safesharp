using System;
using SafeSharp;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using static H;

sealed class Nd
{
    public int V;
    public Shared<Nd>? L;
    public Shared<Nd>? R;
    public string? S;
    public void Deconstruct(out int v, out bool leaf)
    {
        v = V;
        leaf = L is null && R is null;
    }
}

readonly record struct Rp(int A, Shared<Nd>? N);
union Ex(Lf, Br);
struct Lf
{
    public int V;
}

struct Br
{
    public Shared<Nd>? A;
    public int K;
}

interface I
{
    [Pure]
    int Ar();
}

sealed class Sq(int s) : I
{
    public int S => s;

    public int Ar() => s * s;
}

sealed class Ci : I
{
    public int R;
    public int Ar() => 3 * R;
}

static class U
{
    public static Shared<Nd> N(int v, Shared<Nd>? l = null, Shared<Nd>? r = null) => new(new Nd { V = v, L = l, R = r, S = v > 1 ? "s" + v : null });
    public static int F(Shared<Nd>? n) => n switch
    {
        null => 0,
        { Value: { V: > 3 } } => 1,
        { Value.L: null } => 2,
        { Value: { L.Value.V: 1 } } => 3,
        _ => 4
    };
    public static int G(Shared<Nd> n) => n.Value switch
    {
        (1, true) => 1,
        (var v, true) => v * 10,
        { L: { }, R: null } => 5,
        _ => 6
    };
    public static string? H(Rp r) => r switch
    {
        (0, null) => "zn",
        (_, { Value.S: var s }) => s,
        _ => "e"
    };
    public static int J(Ex e) => e switch
    {
        Lf { V: var v } => v,
        Br { A: { Value.V: var w }, K: > 0 } => w + 100,
        Br => -1
    };
    public static int K(Shared<I> i) => i.Value switch
    {
        Sq { S: > 2 } => 1,
        Sq => 2,
        Ci { R: var r } => r,
        _ => 0
    };
    public static bool M((int, Shared<Nd>? ) t) => t is (> 0, not null);
    public static bool P(List<Shared<Nd>?> l, Shared<Nd>? [] a) => a is [{ Value.V: 1 }, null, ..] && l[0] is not null;
}

sealed class N
{
    public int V;
    public string S = "";
    public N? X;
}

static class H
{
    public static int P(int v)
    {
        Console.Write("P" + v + " ");
        return v;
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

    public static N M(int v)
    {
        Console.Write("M" + v + " ");
        return new N
        {
            V = v,
            S = "s" + v
        };
    }
}

static class Program
{
    static void Main()
    {
        W(U.F(null));
        W(U.F(U.N(4)));
        W(U.F(U.N(1)));
        W(U.F(U.N(2, U.N(1))));
        W(U.F(U.N(2, U.N(2))));
        W(U.G(U.N(1)));
        W(U.G(U.N(2)));
        W(U.G(U.N(2, U.N(1))));
        W(U.G(U.N(2, U.N(1), U.N(1))));
        W(U.H(new Rp(0, null)));
        W(U.H(new Rp(1, null)));
        W(U.H(new Rp(1, U.N(1))));
        W(U.H(new Rp(1, U.N(3))));
        W(U.J(new Lf { V = 5 }));
        W(U.J(new Br { A = U.N(6), K = 1 }));
        W(U.J(new Br()));
        W(U.K(new Shared<I>(new Sq(3))));
        W(U.K(new Shared<I>(new Sq(1))));
        W(U.K(new Shared<I>(new Ci { R = 8 })));
        W(U.M((1, U.N(1))));
        W(U.M((1, null)));
        W(U.P([U.N(1)], [U.N(1), null, null ]));
        Console.WriteLine();
    }
}
