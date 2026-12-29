using System;
using SafeSharp;
using System.Collections.Generic;
using static H;

sealed class Cf
{
    public int Port;
    public List<int> L = [1, 2];
}

sealed class Pf(Shared<Cf> c)
{
    public readonly Shared<Cf> C = c;
    public int N = c.Value.L.Count;
}

static class U
{
    public static int Port(this Shared<Cf> c, int k) => c.Value.Port + k;
    public static Shared<Cf> Same(this Shared<Cf> c) => c;
    public static int Do(Func<Shared<Cf>, int> f, Shared<Cf> c) => f(c);
    public static int Dn(Func<int> f) => f() + f();
    public static int Cn(this List<Shared<Cf>> l)
    {
        int s = 0;
        foreach (var c in l)
            s += c.Value.Port;
        return s;
    }

    public static int Pm(params Shared<Cf>? [] v) => v.Length + (v[^1]?.Value.Port ?? 0);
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
        var c = new Shared<Cf>(new Cf { Port = 5 });
        var o = new Shared<Cf>(new Cf { Port = 7 });
        W(c.Port(1));
        W(c.Same() == c);
        W(U.Do(x => x.Value.Port * 2, c));
        static int Two(Shared<Cf> s) => s.Value.Port * 3;
        W(Two(c));
        W(U.Do(Two, o));
        W(U.Dn(() => c.Value.Port + o.Port(1)));
        List<Shared<Cf>> l = [c, o, c];
        W(l.Cn());
        W(l[^1] == c);
        W(l[^2].Value.L[^1]);
        l[^1] = o;
        W(l[2] == o);
        W(U.Pm(c, o));
        Shared<Cf>? [] a = [o, c];
        W(a[^1]?.Value.Port ?? 0);
        a[^2] = c;
        W(a[0] == c);
        W(new Pf(c).N);
        W(new Pf(o).C == o);
        Shared<Cf>? z = null;
        U.Dn(() =>
        {
            z ??= c;
            return z is { Value.Port: 5 } ? 1 : 0;
        });
        W(z == c);
        U.Dn(() =>
        {
            (z, _) = (o, 1);
            return 0;
        });
        W(z == o);
        static Shared<Cf>? Nn(Shared<Cf>? s, bool b) => b ? s : null;
        W(Nn(c, true) == c);
        W(Nn(c, false)is null);
        static int Lt(List<Shared<Cf>> v) => U.Dn(() => v[0].Value.Port);
        W(Lt(l));
        Console.WriteLine();
    }
}
