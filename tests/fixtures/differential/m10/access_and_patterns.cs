using System;
using static H;

sealed class A
{
    public A? N;
    public int? O;
    public (int X, string? S) T;
    public int[]? R;
    public E1 E;
    public S1 Q;
    public int? M(int? v) => v + O;
}

enum E1
{
    P,
    Q
}

struct S1
{
    public int K;
    public int? L;
}

static class U
{
    public static A? Mk(int v)
    {
        W(v);
        return v == 0 ? null : new A
        {
            O = v,
            E = E1.Q,
            R = [v, v + 1],
            T = (v, "t"),
            Q = new S1
            {
                K = v
            }
        };
    }

    public static int? F(A? a) => a?.R?[0];
    public static bool G(A? a) => a?.E is E1.Q;
    public static int H(A? a) => a?.E switch
    {
        null => 0,
        E1.P => 1,
        E1.Q => 2,
        _ => 3
    };
    public static int I(in A? a) => a?.O switch
    {
        > 3 => 1,
        null => 2,
        _ => 3
    };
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
        W(U.F(null) ?? -1);
        W(U.F(U.Mk(4)) ?? -1);
        W(U.G(null));
        W(U.G(U.Mk(3)));
        W(U.H(U.Mk(2)));
        W(U.H(null));
        W(U.Mk(5)?.M(3) ?? 0);
        W(U.Mk(0)?.M(P(3)) ?? 0);
        A? a = U.Mk(6);
        W(a?.T.X ?? 0);
        W(a?.T.S);
        var t = a?.T;
        W(t is (6, "t"));
        W(t?.S?.Length ?? 9);
        S1? q = a?.Q;
        W(q?.K ?? 0);
        W(q?.L ?? 3);
        W(a?.Q.L is null);
        W(a?.Q.K + a?.R?[1] ?? 0);
        int? z = a?.O;
        z ??= 3;
        W(z ?? 0);
        (int? U, string? V) w = (a?.O, a?.T.S);
        W(w is (6, "t"));
        W(a?.R?.Length > 1 ? 1 : 0);
        W(a?.N?.O is null);
        W((a?.N?.O, a?.O)is (null, > 5));
        bool b = a?.O == a?.R?[0];
        W(b);
        long? lo = a?.O;
        W(lo == 6L);
        double dd = a?.O ?? 1.5;
        W(dd > 5);
        W(I2(in a));
        static int I2(in A? a) => U.I(in a);
        A? [] arr = [a, null ];
        W(arr[1]?.O is null);
        Console.WriteLine();
    }
}
