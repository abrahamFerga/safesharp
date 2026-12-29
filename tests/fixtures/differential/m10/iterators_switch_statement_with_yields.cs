using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> G(string? s)
    {
        switch (s)
        {
            case null:
                yield return 0;
                break;
            case "a":
                yield return 1;
                break;
            case "b":
                yield return 2;
                break;
            case { Length: var n }when n > 2:
                yield return n;
                break;
            default:
                yield return 9;
                break;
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
        foreach (string? k in (string? [])[null, "a", "b", "long", "zz"])
        {
            foreach (int x in U.G(k))
            {
                W(x);
            }

            W("|");
        }

        Console.WriteLine();
    }
}
