using System;
using static H;

sealed class A
{
    public int? O;
    public string? S;
    public int V;
    public int[] R = [1, 2, 3];
    public (int X, int Y) T;
    public int P { get; set; }
}

static class U
{
    public static void Do(Action f)
    {
        f();
        f();
    }

    public static int Get(Func<int> f) => f() + f();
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
        int? n = null;
        string? s = null;
        U.Do(() => n ??= P(3));
        W(n ?? 0);
        U.Do(() => s ??= Q("x"));
        W(s);
        int a = 1, b = 2;
        U.Do(() => (a, b) = (b, a + b));
        W(a);
        W(b);
        (int X, int Y) t = (1, 2);
        U.Do(() => t.X += 2);
        W(t.X);
        U.Do(() => (t.Y, t.X) = t);
        W(t.X);
        W(t.Y);
        var o = new A();
        U.Do(() => o.O ??= P(4));
        W(o.O ?? 0);
        U.Do(() => o.S ??= "s");
        W(o.S);
        U.Do(() => o.R[^1]++);
        W(o.R[2]);
        U.Do(() => (o.V, o.P) = (o.P + 1, o.V));
        W(o.V);
        W(o.P);
        U.Do(() => o.T.X ^= 5);
        W(o.T.X);
        U.Do(() => (o.R[0], o.R[^1]) = (o.R[^1], o.R[0]));
        W(o.R[0]);
        int[] r = [1, 2];
        U.Do(() => r[^1] += r[0]);
        W(r[1]);
        int c = 0;
        U.Do(() =>
        {
            if (r is [1, var y] && y > 2)
                c += y;
        });
        W(c);
        U.Do(() =>
        {
            switch (n)
            {
                case { } v when v > 2:
                    c += v;
                    break;
                default:
                    c = -1;
                    break;
            }
        });
        W(c);
        W(U.Get(() => n is> 2 ? 1 : 0));
        U.Do(() =>
        {
            if (int.TryParse("12", out int z))
                c += z;
        });
        W(c);
        U.Do(() =>
        {
            if (int.TryParse("12", out c))
                W(c);
        });
        U.Do(() => c = o?.V ?? 3);
        W(c);
        N? nn = null;
        W(U.Get(() => nn?.V ?? 4));
        nn = M(6);
        W(U.Get(() => nn?.V ?? 4));
        U.Do(() => nn = null);
        W(nn == null);
        U.Do(() =>
        {
            var(h, i) = t;
            c = h - i;
        });
        W(c);
        U.Do(() =>
        {
            foreach (var(h, i)in ((int, int)[])[(1, 2), (3, 4)])
                c += h * i;
        });
        W(c);
        int? [] e = [null ];
        U.Do(() => e[0] ??= 8);
        W(e[0] ?? 0);
        W(U.Get(() => (a, b) switch
        {
            (> 100, _) => 1,
            (_, var q) => q
        }));
        Console.WriteLine();
    }
}
