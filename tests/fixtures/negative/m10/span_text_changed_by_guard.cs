using System;
using static H;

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
        Span<string?> s = new string? [1];
        s[0] = "a" + P(1);
        switch (s[0])
        {
            case "a1" when Ch(s):
                W("a");
                break;
            case "a1":
                W("old");
                break;
            case { } q:
                W(q);
                break;
            default:
                W("new");
                break;
        }

        static bool Ch(Span<string?> x)
        {
            x[0] = "zz";
            return false;
        }

        Console.WriteLine();
    }
}
