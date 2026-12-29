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
        int[] a = [1, 2];
        static Span<int> Mid(Span<int> s) => s.Slice(1);
        var m = Mid(a);
        a[0] = 3;
        m[0] = 1;
        static ReadOnlySpan<int> Bad()
        {
            int[] q = [P(1), 2];
            return q;
        }

        W(Bad().Length);
        Console.WriteLine();
    }
}
