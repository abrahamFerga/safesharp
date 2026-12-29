using System;
using static H;

sealed class A
{
    public int V;
    public int? O;
    public string S = "abc";
    public N? K;
    public bool B;
    public int Twice(int k) => V * k;
    public (int X, string Y) Pair => (V, S);

    public A? Next;
}

static class U
{
    public static A? F(int v)
    {
        W(v);
        return v == 0 ? null : new A
        {
            V = v,
            O = v > 5 ? v : null,
            B = v > 3
        };
    }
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
        A? a = U.F(4);
        A? n = U.F(0);
        int? x = a?.V;
        int? y = n?.V;
        W(x ?? -1);
        W(y ?? -1);
        W(a?.V == 4);
        W(n?.V == 4);
        W(n?.V != 4);
        W(a?.V > 3);
        W(n?.V > 3);
        W(n?.V < 3);
        W(a?.V is null);
        W(n?.V is null);
        W(n?.V == null);
        W(a?.V != null);
        int? s = a?.V + 3;
        W(s.Value);
        s = n?.V + 3;
        W(s.HasValue);
        s = a?.V + n?.V;
        W(s is null);
        W($"<{a?.V}|{n?.V}|{a?.B}|{n?.B}|{a?.V:D3}>");
        W(a?.O ?? 77);
        W(U.F(7)?.O ?? 78);
        W(n?.O ?? 79);
        W(a?.S.Length ?? 0);
        W(n?.S.Length is null);
        W(a?.S[1] == 'b');
        W(n?.S[1] == 'b');
        W(U.F(3)?.Twice(5) ?? 0);
        W(U.F(0)?.Twice(P(5)) ?? P(1));
        int? z = a?.Twice(2);
        z += 4;
        W(z.Value);
        if (a?.B == true)
            W("yes");
        if (n?.B != true)
            W("no");
        if (a?.V is> 3)
            W("p");
        if (n?.V is> 3)
            W("q");
        if (a?.V is { } v)
            W(v);
        if (n?.V is not { } w)
            W("none");
        else
            W(w);
        bool? b = n?.B;
        W(b ?? true);
        var p = a?.Pair;
        W(p?.X ?? 0);
        W(p?.Y);
        W(n?.Pair.Y);
        W((n?.Pair)is null);
        switch (a?.V)
        {
            case 4:
                W("four");
                break;
            case null:
                W("null");
                break;
            default:
                W("other");
                break;
        }

        W(n?.V switch
        {
            null => "N",
            > 3 => "G",
            _ => "L"
        });
        Console.WriteLine();
    }
}
