using System;
using static H;

static class U
{
    public static (int, int? ) F()
    {
        W("F");
        return (3, null);
    }

    public static int? G(int v)
    {
        W("G");
        return v;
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
        switch (U.F())
        {
            case (3, null)when P(1) == 2:
                W("a");
                break;
            case (3, _)when P(2) == 2:
                W("b");
                break;
            default:
                W("c");
                break;
        }

        switch (U.G(4))
        {
            case 3:
                break;
            case { } v when v > P(3):
                W(v);
                break;
            case null:
                break;
        }

        W(U.G(7)is> 3 and < 9);
        W((U.G(1), U.G(2)) switch
        {
            (1, var y) => y ?? 0,
            _ => 5
        });
        W(U.F()is (_, not null));
        int? n = 3;
        switch (n)
        {
            case 3 when (n = null)is null:
                W("set");
                break;
            default:
                W("d");
                break;
        }

        W(n is null);
        (int, int) t = (1, 2);
        switch (t)
        {
            case (1, _)when Ch(ref t):
                W("no");
                break;
            case (1, 2):
                W("old");
                break;
            default:
                W("new");
                break;
        }

        W(t.Item1);
        static bool Ch(ref (int, int) t)
        {
            t = (5, 6);
            return false;
        }

        Console.WriteLine();
    }
}
