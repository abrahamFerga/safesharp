using System;
using static H;

sealed class C
{
    public int? P;
    public C? N;
    public string? Name;
    public string Real = "r";
    public int V = 3;
    public (int A, int? B) T = (1, null);
    public int? M2()
    {
        W("m");
        return P;
    }

    public int? []? A;
    public int? this[int i] => i == 0 ? null : i;
}

static class U
{
    public static int? F()
    {
        W("F");
        return 7;
    }

    public static (int A, int? B)? Tn(bool b)
    {
        if (b)
            return (2, null);
        return null;
    }

    public static C? No() => null;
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
}

static class Program
{
    static void Main()
    {
        C? c = new C();
        int? q = 5;
        int? r = c?.P ?? q;
        W(r ?? -1);
        W(c?.M2() ?? U.F() ?? -1);
        W((c?.M2() ?? U.F())is 7);
        (int A, int? B)? t = U.Tn(true);
        int? x = 4;
        W((t?.B ?? x) ?? -1);
        int? []? a = [null, 2];
        W((a?[0] ?? q) ?? -1);
        W((a?[1] ?? q) ?? -1);
        if (c != null)
        {
            c.N = new C();
            W((c.N?.P ?? U.F()) ?? -1);
            c.N.P = 9;
            W((c.N?.P ?? U.F()) ?? -1);
            W((c.N?.N?.P ?? c.N?.P ?? U.F()) ?? -1);
            W((c.N?.N?.P ?? c?.P ?? q) ?? -1);
            W(c?.N?.V ?? 8);
            W(c?.N?.N?.V ?? 8);
            W(c?.N?.T.B ?? q ?? -1);
        }

        W(c?.Name ?? "x");
        W(U.No()?.Name ?? "y");
        W(U.No()?.Real ?? "z");
        W(c?.Real ?? "z");
        string? s = c?.Name ?? c?.N?.Name ?? null;
        W(s is null);
        W(c?.Name ?? c?.N?.Name ?? "e");
        W(U.No()?.P ?? c?.P ?? 6);
        W((c?[0] ?? q) ?? -1);
        W((c?[3] ?? q) ?? -1);
        q = null;
        q ??= c?.P ?? c?.N?.P ?? 1;
        W(q ?? -1);
        int? z = c?.P ?? null;
        W(z is null);
        z = U.No()?.V ?? c?.P ?? c?.V;
        W(z ?? -1);
        W(U.No()?.V ?? c?.P ?? U.No()?.P ?? 12);
        long? lg = c?.P ?? 4L;
        W(lg == 4);
        Console.WriteLine();
    }
}
