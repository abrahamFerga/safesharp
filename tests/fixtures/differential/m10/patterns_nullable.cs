using System;
using static H;

static class U
{
    public static string F(int? n) => n switch
    {
        null => "null",
        0 => "0",
        > 3 and < 9 => "mid",
        < 0 => "neg",
        int v when v % 2 == 0 => "even" + v,
        { } v => "v" + v
    };
    public static int G(int? n)
    {
        switch (n)
        {
            case null:
                return -1;
            case> 3:
                return 1;
            case 2 or 3:
                return 2;
            case { } v:
                return v + 100;
        }
    }

    public static int H(bool? b) => b switch
    {
        true => 1,
        false => 2,
        null => 3
    };
    public static int I(char? c)
    {
        switch (c)
        {
            case >= 'a' and <= 'z':
                return 1;
            case 'A':
                return 2;
            case null:
                return 3;
            default:
                return 4;
        }
    }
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
        foreach (int? n in new int? []
        {
            null,
            0,
            5,
            -3,
            10,
            11
        }

        )
        {
            W(U.F(n));
            W(U.G(n));
        }

        W(U.H(true));
        W(U.H(false));
        W(U.H(null));
        W(U.I('q'));
        W(U.I('A'));
        W(U.I(null));
        W(U.I('0'));
        int? x = 4;
        W(x is> 3);
        W(x is not > 3);
        W(x is 4 or 5);
        W(x is int);
        W(x is null);
        W(x is not null);
        W(x is { });
        W(x is not { });
        if (x is { } v)
            W(v);
        if (x is int w && w > 3)
            W(w);
        if (x is not int q)
            W("no");
        else
            W(q);
        x = null;
        W(x is not 3);
        W(x is null or > 3);
        if (x is var any)
            W(any is null);
        double? d = 2.5;
        if (d is { } dd)
            W(dd > 2);
        W(d is null);
        (int, string)? t = (1, "a");
        W(t is (1, "a"));
        W(t is null);
        W(t is (_, "b"));
        if (t is var (o, s2))
        {
            W(o);
            W(s2);
        }

        if (t is (var p, var r))
        {
            W(p);
            W(r);
        }

        W(t switch
        {
            null => "n",
            (1, var s) => "one" + s,
            _ => "o"
        });
        t = null;
        W(t is (1, _));
        W(t is not (1, _));
        W(t switch
        {
            null => "n",
            (1, var s) => "one" + s,
            _ => "o"
        });
        (int? A, int? B) u = (null, 3);
        W(u is (null, 3));
        W(u is (null, > 3));
        W(u is ({ } a, _));
        W(u switch
        {
            (null, null) => 0,
            (null, var b) => b ?? -1,
            (var a1, null) => a1 ?? -2,
            (int a1, int b) => a1 + b
        });
        Console.WriteLine();
    }
}
