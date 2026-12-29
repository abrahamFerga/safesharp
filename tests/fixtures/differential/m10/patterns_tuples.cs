using System;
using static H;

enum E1
{
    A,
    B,
    C
}

static class U
{
    public static string F(int a, int b) => (a, b) switch
    {
        (0, 0) => "zero",
        (0, > 1) => "0big",
        (0, _) => "0",
        (< 0, < 0) => "neg",
        (var x, 1 or 2)when x > 10 => "x" + x,
        (_, var y) => "y" + y
    };
    public static int G(string s, bool b)
    {
        switch ((s, b))
        {
            case ("a", true):
                return 1;
            case ("a", false):
                return 2;
            case ("b" or "c", _):
                return 3;
            case (_, true):
                return 4;
            default:
                return 5;
        }
    }

    public static string H(E1 a, E1 b) => (a, b) switch
    {
        (E1.A, E1.A) => "AA",
        (E1.A, var o) => "A?" + (int)o,
        (var o, E1.A) => "?A" + (int)o,
        _ => "??"
    };
    public static bool I(int x, int y) => (x, y)is (0, > 1);
    public static bool J(int x, int y) => (x, y)is not (0, > 1);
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
        W(U.F(0, 0));
        W(U.F(0, 5));
        W(U.F(0, 1));
        W(U.F(-1, -2));
        W(U.F(11, 2));
        W(U.F(10, 2));
        W(U.G("a", true));
        W(U.G("a", false));
        W(U.G("c", false));
        W(U.G("z", true));
        W(U.G("z", false));
        W(U.H(E1.A, E1.A));
        W(U.H(E1.A, E1.C));
        W(U.H(E1.B, E1.A));
        W(U.H(E1.B, E1.B));
        W(U.I(0, 2));
        W(U.I(0, 1));
        W(U.J(0, 2));
        (int A, string? B) t = (3, "k");
        W(t is (3, "k"));
        W(t is (3, null));
        W(t is { A: 3 });
        W(t is { A: > 3 } or { B: "k" });
        W(t is { Item1: 3, B.Length: 1 });
        if (t is (var a, { } b))
        {
            W(a);
            W(b);
        }

        if (t is var (c, d))
        {
            W(c);
            W(d);
        }

        if (t is (A: 3, B: { Length: > 0 } g))
            W(g);
        t.B = null;
        W(t is (_, null));
        W(t is (3, not null));
        W(t is (int, _));
        ((int, int) P, (string, bool) Q) n = ((1, 2), ("q", true));
        W(n is ((1, _), ("q", true)));
        W(n is ((_, 3), _));
        W(n is { P.Item2: 2, Q: (_, true) });
        if (n is ((var u, var v), var w))
        {
            W(u + v);
            W(w.Item1);
        }

        if ((P(1), Q("s"))is (1, "s") and var (z, _))
            W(z);
        W((P(1), P(2))is (2, 2));
        (int, int)[] ps = [(0, 1), (1, 0), (2, 2)];
        foreach (var p in ps)
        {
            W(p switch
            {
                (0, _) => "l",
                (_, 0) => "t",
                (var i, var j)when i == j => "d" + i,
                _ => "n"
            });
        }

        Console.WriteLine();
    }
}
