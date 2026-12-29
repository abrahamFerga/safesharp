using System;
using static H;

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
        int[] a = [1, 2];
        Span<int> s = a;
        switch (s[0])
        {
            case 1 when Ch(s):
                W("a");
                break;
            case 1:
                W("old");
                break;
            default:
                W("new");
                break;
        }

        static bool Ch(Span<int> x)
        {
            x[0] = 9;
            return false;
        }

        Console.WriteLine();
    }
}
