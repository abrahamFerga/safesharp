using System;
using System.Collections.Generic;
using static H;

readonly record struct R(int X, string? Y);
record struct R2(R A, int? B);
readonly struct P2
{
    public readonly int A;
    public readonly int B;
    public P2(int a, int b)
    {
        A = a;
        B = b;
    }

    public void Deconstruct(out int a, out int b)
    {
        a = A;
        b = B;
    }

    public void Deconstruct(out int a, out int b, out int sum) => (a, b, sum) = (A, B, A + B);
}

sealed class C
{
    public int V;
    public C? Next;
    public void Deconstruct(out int v, out bool last)
    {
        v = V;
        last = Next == null;
    }
}

static class U
{
    public static string F(R r) => r switch
    {
        (0, _) => "zero",
        (> 5, "a") => "big a",
        (var x, { Length: 2 } y) => y + x,
        _ => "else"
    };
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
        W(U.F(new R(0, "q")));
        W(U.F(new R(6, "a")));
        W(U.F(new R(6, "zz")));
        W(U.F(new R(1, "z")));
        var q = new R2(new R(1, "k"), null);
        W(q is ((1, "k"), null));
        W(q is ((1, "k"), { }));
        W(q is { A: (_, "k") });
        if (q is ((var a, var b), var c))
        {
            W(a);
            W(b);
            W(c is null);
        }

        var p = new P2(3, 4);
        W(p is (3, 4));
        W(p is (3, 5));
        W(p is (_, _, 7));
        W(p switch
        {
            (3, var y)when y > 9 => 1,
            (var x, _) and { B: 4 } => x,
            _ => 0
        });
        if (p is (var i, var j))
            W(i * j);
        C? o = new C
        {
            V = 5,
            Next = new C
            {
                V = 6
            }
        };
        W(o is (5, false));
        W(o.Next is (6, true));
        W(o is (5, true));
        W(o is C (5, _));
        W(o is (_, _) { Next: null });
        o = null;
        W(o is (5, _));
        W(o is not (5, _));
        var d = new Dictionary<int, string>
        {
            [1] = "one"
        };
        foreach (var kv in d)
        {
            W(kv is (1, "one"));
            W(kv is { Key: 1 });
            W(kv switch
            {
                (2, _) => 2,
                (_, var s) => s.Length
            });
        }

        Console.WriteLine();
    }
}
