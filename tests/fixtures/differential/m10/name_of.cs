using System;
using System.Collections.Generic;
using static H;

sealed class A(string text, int count)
{
    int _f;
    public int Prop => _f;

    public string N() => nameof(text) + nameof(_f) + nameof(A.Prop) + nameof(List<int>.Count);
    public int C = count;
    public const string K = nameof(K);
    static readonly string R = nameof(R) + nameof(Program);
    public static string Rr() => R;
    static readonly string Ka = nameof(Kb) + "a";
    static readonly string Kb = nameof(Kb);
    public static string Kk() => Ka + Kb;
}

static class U
{
    public static string F<T>(int value, N? n)
    {
        return nameof(value) + nameof(T) + nameof(n.S) + nameof(System.Math.Abs) + nameof(F) + nameof(n);
    }

    public static string G(Func<string> f) => f();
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
    static string Unbound() => nameof(System.Collections.Generic.List<>) + nameof(System.Collections.Generic.Dictionary<,>);

    static void Main()
    {
        var a = new A("t", 1);
        W(a.N());
        W(A.K);
        W(A.Rr());
        W(A.Kk());
        W(U.F<int>(1, null));
        int local = 3;
        N o = M(1);
        W(U.G(() => nameof(o)));
        N p = o;
        W(U.G(() => nameof(o) + nameof(local)));
        W(p.V);
        switch ("local")
        {
            case nameof(local):
                W("hit");
                break;
        }

        static string L(int zz) => nameof(zz) + nameof(L);
        W(L(1));
        if (p == null)
            throw new ArgumentNullException(nameof(p));
        W($"{nameof(a.C)}={a.C}");
        Console.WriteLine(Unbound());
    }
}
