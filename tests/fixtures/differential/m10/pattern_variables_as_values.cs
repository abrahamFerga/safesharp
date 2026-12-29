using System;
using System.Collections.Generic;
using static H;

sealed class B2
{
    public string? S;
    public (int A, string? B) T;
    public Node? O;
}

readonly record struct Rs2(int A, string? S);
sealed class Node
{
    public int V;
}

static class U
{
    public static string? A(string? s) => s switch
    {
        "a" => "b",
        var t => t
    };
    public static string? B(string? s) => s is var t ? t : "n";
    public static string? C(string? s) => s is not { } t ? null : t;
    public static string D(string? s) => s is { } t ? t : "none";
    public static string E(string? s) => s switch
    {
        null => "null",
        { } t => t
    };
    public static (int, string? ) F((int A, string? B) p) => p switch
    {
        (0, _) => (9, "zero"),
        var t => t
    };
    public static string? G((int A, string? B) p) => p switch
    {
        (0, var b) => b,
        (_, { } c) => c,
        _ => null
    };
    public static string? H(B2 b) => b is { S: var s, T: (_, var u) } ? s ?? u : "no";
    public static string? I(string? [] a) => a is [var f, ..] ? f : "empty";
    public static string? J(Rs2 r) => r switch
    {
        (1, var s) => s,
        { S: var s } => s
    };
    public static string? K(string? a) => a is var b && b is var c ? c : null;
    public static string L(string? [] a) => a is [_, { Length: 1 } f] ? f : "x";
    public static (int, int? ) M((int, int? )? p) => p is { } v ? v : (0, 0);
    public static string? N(KeyValuePair<int, string?> p) => p is (1, var v) ? v : "k";
    public static (int, string? )? O((int, string? )? p) => p switch
    {
        null => null,
        { } v => v
    };
    public static char P(string s) => s is [_, var c, ..] ? c : '-';
    public static Node? R(Node? n) => n is var m ? m : null;
    public static Node S(Node? n) => n is { } m ? m : new Node
    {
        V = 77
    };
    public static string? T(string? a, bool b)
    {
        string? r = b ? a is var x ? x : "p" : "q";
        return r;
    }

    public static string? V((int, (string? A, int) B) t) => t is (_, (var a, _)) ? a : t is { B.A: var w } ? w : "z";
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
        W(U.A("a"));
        W(U.A(null));
        W(U.A("c"));
        W(U.B(null));
        W(U.B("k"));
        W(U.C(null));
        W(U.C("l"));
        W(U.D(null));
        W(U.D("m"));
        W(U.E(null));
        W(U.E("n"));
        W(U.F((0, null)).Item2);
        W(U.F((1, null)).Item2);
        W(U.F((1, "o")).Item2);
        W(U.G((0, null)));
        W(U.G((2, "p")));
        W(U.G((2, null)));
        W(U.H(new B2 { S = null, T = (1, "u") }));
        W(U.H(new B2()));
        W(U.I([null, "a"]));
        W(U.I(["b"]));
        W(U.J(new Rs2(1, null)));
        W(U.J(new Rs2(2, "q")));
        W(U.K(null));
        W(U.K("r"));
        W(U.L([null, "s"]));
        W(U.L([null, null ]));
        W(U.M(null).Item2 ?? -1);
        W(U.M((1, null)).Item2 ?? -1);
        W(U.N(new KeyValuePair<int, string?>(1, null)));
        W(U.O((3, null))is (3, null));
        W(U.O(null)is null);
        W(U.P("xy") == 'y');
        W(U.R(new Node { V = 5 })?.V ?? 0);
        W(U.R(null) is null);
        W(U.S(null).V);
        W(U.S(new Node { V = 6 }).V);
        W(U.T(null, true));
        W(U.T("t", true));
        W(U.V((1, (null, 2))));
        string? loc = "z" + P(1);
        string? r1 = loc switch
        {
            "a" => "b",
            var t => t
        };
        W(r1);
        W(loc);
        Console.WriteLine();
    }
}
