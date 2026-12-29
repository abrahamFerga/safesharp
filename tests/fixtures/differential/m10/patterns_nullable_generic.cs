using System;
using static H;

static class U
{
    public static int F<T>(T? x, T d)
        where T : unmanaged
    {
        if (x is { } v)
        {
            d = v;
        }

        W(x is null);
        W(x is T);
        W(x is not null and T);
        (T A, int? B) t = (d, null);
        W(t is (_, null));
        switch (x)
        {
            case null:
                return 0;
            case { } w:
                d = w;
                return 1;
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
        W(U.F<int>(3, 4));
        W(U.F<bool>(null, true));
        Console.WriteLine();
    }
}
