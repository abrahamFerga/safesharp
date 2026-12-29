using System;
using SafeSharp;
using static H;

sealed class Cf
{
    public int Port;
}

sealed class Pg(Shared<Cf> cf, Shared<Cf>? alt)
{
    public int P() => cf.Value.Port + (alt?.Value.Port ?? 100);
    public Shared<Cf> Get() => cf;
    public void Set(Shared<Cf>? o)
    {
        alt = o;
    }

    public int Lam(Func<int, int> f) => f(cf.Value.Port);
    public int Lam2() => Lam(x => x + cf.Value.Port);
    public bool Is(Shared<Cf> x) => cf == x && alt is { Value.Port: > 6 };
    public Shared<Cf>? Alt() => alt;
    public void Fill(Shared<Cf> x)
    {
        alt ??= x;
    }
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
        var c = new Shared<Cf>(new Cf { Port = 5 });
        var o = new Shared<Cf>(new Cf { Port = 7 });
        var p = new Pg(c, null);
        W(p.P());
        W(p.Get() == c);
        p.Fill(o);
        p.Fill(c);
        W(p.P());
        W(p.Lam2());
        W(p.Is(c));
        W(p.Alt() == o);
        p.Set(null);
        W(p.Alt()is null);
        Console.WriteLine();
    }
}
