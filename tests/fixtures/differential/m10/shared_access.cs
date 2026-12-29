using System;
using SafeSharp;
using System.Collections.Generic;
using static H;

sealed class Cf
{
    public int Port;
    public string? Host;
    public int? Limit;
    public Shared<Cf>? Up;
    public (int A, string? B) T;
    public int Twice() => Port * 2;
}

sealed class Ho
{
    public Shared<Cf>? C;
    public Shared<Cf> R = new Shared<Cf>(new Cf { Port = 9 });
}

static class U
{
    public static Shared<Cf>? Mk(int v)
    {
        W(v);
        return v == 0 ? null : new Shared<Cf>(new Cf { Port = v, Host = v > 2 ? "h" + v : null, Limit = v > 3 ? v : null });
    }

    public static int Po(this Shared<Cf> c) => c.Value.Port;
    public static Shared<Cf> Or(Shared<Cf>? a, Shared<Cf> b) => a ?? b;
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
        Shared<Cf>? c = U.Mk(1);
        Shared<Cf>? n = U.Mk(0);
        W(c?.Value.Port ?? -1);
        W(n?.Value.Port ?? -1);
        W(c?.Value.Host ?? "none");
        W(c?.Value.Limit ?? 7);
        int? l = c?.Value.Limit;
        W(l is null);
        W(n?.Value.Twice() ?? 3);
        W(c?.Value.Twice() ?? 3);
        n ??= c;
        W(n == c);
        W(U.Mk(5)?.Value.Limit ?? 0);
        W(U.Mk(5)?.Value.Host);
        W(c?.Po() ?? 4);
        W(U.Mk(0)?.Po() ?? 4);
        var h = new Ho();
        W(h.C?.Value.Port ?? 1);
        h.C ??= U.Mk(2);
        h.C ??= U.Mk(3);
        W(h.C?.Value.Port ?? 1);
        W(h?.R.Value.Port ?? 2);
        W(h?.C?.Value.Host?.Length ?? 2);
        List<Shared<Cf>?> li = [null, c, h?.C];
        W(li[0]?.Value.Port ?? 0);
        if (li[0] == null)
            li[0] = U.Mk(6);
        W(li[0]?.Value.Port ?? 0);
        W(li[^1]?.Value.Port ?? 0);
        var d = new Dictionary<int, Shared<Cf>>();
        if (c != null)
            d[1] = c;
        W(d[1].Value.Port);
        Console.WriteLine();
    }
}
