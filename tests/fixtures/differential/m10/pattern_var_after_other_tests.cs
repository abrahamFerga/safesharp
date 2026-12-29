using System;
using static H;

sealed class Nd
{
    public int V;
    public Nd? N;
}

static class U
{
    public static int A(in Nd? n)
    {
        if (n != null && n is var m)
            return m.V;
        return -1;
    }

    public static int D(in Nd? n) => n switch
    {
        null => -1,
        var m => m.V
    };
    public static int E(in Nd? n)
    {
        switch (n)
        {
            case null:
                return -1;
            case { V: 1 }when n.N == null:
                return 5;
            case var m:
                return m.V;
        }
    }

    public static int F(Nd n) => n is var m ? m.V : 0;
    public static int G(in Nd n) => n.N is var m && m != null && m.N is var k && k != null ? k.V : -6;
    public static int J(in Nd? n) => n switch
    {
        { V: > 5 } => 1,
        var m when m is null => 2,
        var m => m?.V ?? 9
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
        Nd? z = null;
        Nd? o = new Nd
        {
            V = 4,
            N = new Nd
            {
                V = 5,
                N = new Nd
                {
                    V = 6
                }
            }
        };
        W(U.A(in z));
        W(U.A(in o));
        W(U.D(in z));
        W(U.D(in o));
        W(U.E(in z));
        W(U.E(in o));
        W(U.F(new Nd { V = 8 }));
        W(U.G(in o));
        W(U.J(in z));
        W(U.J(in o));
        int[]? ar = [1, 2];
        if (ar is var ab && ab != null)
        {
            Span<int> sp = ab;
            sp[0] = 7;
        }

        W(ar![0]);
        ar = null;
        if (ar is var ac && ac != null)
        {
            ReadOnlySpan<int> sp = ac;
            W(sp.Length);
        }

        Console.WriteLine();
    }
}
