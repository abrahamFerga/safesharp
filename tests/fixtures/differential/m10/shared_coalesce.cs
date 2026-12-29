using System;
using SafeSharp;
using static H;

sealed class Cf
{
    public int Port;
}

static class U
{
    public static Shared<Cf>? Mk(int v)
    {
        W(v);
        return v == 0 ? null : new Shared<Cf>(new Cf { Port = v });
    }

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
        var b = new Shared<Cf>(new Cf { Port = 3 });
        W(U.Or(null, b).Value.Port);
        W(U.Or(U.Mk(4), b).Value.Port);
        var x = U.Mk(0) ?? U.Mk(5) ?? b;
        W(x.Value.Port);
        Shared<Cf>? q = null;
        q ??= b;
        W(q == b);
        Console.WriteLine();
    }
}
