using System;
using static H;

sealed class A
{
    public int? O;
    public int? Q { get; set; }

    public (int? X, string? Y) T;
    public string? S;
    public int? this[int i]
    {
        get
        {
            W("g" + i);
            return O;
        }

        set
        {
            W("s" + i);
            O = value;
        }
    }
}

static class U
{
    public static A F(ref A a)
    {
        W("F");
        return a;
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
        var a = new A();
        a.O ??= P(3);
        a.O ??= P(4);
        W(a.O.Value);
        a.Q ??= 5;
        a.Q ??= 6;
        W(a.Q.Value);
        a.T.X ??= 7;
        a.T.X ??= 8;
        a.T.Y ??= "seven";
        a.T.Y ??= Q("no");
        W(a.T.X.Value);
        W(a.T.Y);
        a.S ??= "s";
        W(a.S);
        a.O = null;
        a[P(1)] ??= P(2);
        a[P(1)] ??= P(2);
        (int? K, string? L) t = (null, null);
        t.K ??= 1;
        t.L ??= "l";
        t.K ??= 2;
        t.L ??= "m";
        W(t.K.Value);
        W(t.L);
        int? [] r = new int? [2];
        r[1] ??= 9;
        r[1] ??= 10;
        W(r[1] ?? 0);
        W(r[0] ?? -1);
        int? x = null;
        int? y = 4;
        x ??= y;
        W(x ?? 0);
        x = null;
        x ??= null;
        W(x is null);
        var arr = new (int? A, string? B)[2];
        arr[1].A ??= 3;
        arr[1].B ??= "b";
        W(arr[1].A ?? 0);
        W(arr[1].B);
        W(arr[0].B);
        Console.WriteLine();
    }
}
