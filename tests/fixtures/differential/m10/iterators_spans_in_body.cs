using System;
using System.Collections.Generic;
using static H;

static class U
{
    public static IEnumerable<int> G()
    {
        yield return 1;
        yield return 2;
    }

    public static IEnumerable<int> H(int[] a)
    {
        for (int i = 0; i < 2; i++)
        {
            {
                ReadOnlySpan<int> sp = a.AsSpan(i);
                W(sp[0] is> 1 and var f ? f : -1);
            }

            yield return i;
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
        int[] a = [1, 2, 3, 4];
        foreach (int x in U.G())
        {
            Span<int> s = x > 1 ? a.AsSpan(0, x) : a.AsSpan(x);
            s[0] += 10;
            foreach (int v in s)
            {
                W(v);
            }
        }

        foreach (int x in U.H(a))
        {
            W(x);
        }

        Console.WriteLine();
    }
}
