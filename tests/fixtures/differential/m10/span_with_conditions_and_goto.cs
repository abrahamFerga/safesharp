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
        int[] a = [1, 2, 3];
        int[] b = [7, 8];
        bool f = P(1) == 1;
        ReadOnlySpan<int> r = f ? a : b;
        W(r.Length);
        Span<int> w = f ? b.AsSpan(1) : a.AsSpan();
        w[0] = 70;
        W(b[1]);
        if (!f)
            goto end;
        {
            Span<int> q = stackalloc int[4];
            q[3] = 3;
            if (f)
                goto end;
            W("no");
        }

        end:
            W(a[^1]);
        ReadOnlySpan<int> l = a;
        W(l[1]);
        w = a;
        w[2]++;
        w[2] += 4;
        W(a[2]);
        Console.WriteLine();
    }
}
