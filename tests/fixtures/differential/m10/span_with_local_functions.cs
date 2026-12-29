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
        int[] a = [1, 2, 3, 4];
        static int Sum(ReadOnlySpan<int> s)
        {
            int t = 0;
            foreach (int x in s)
                t += x;
            return t;
        }

        static ReadOnlySpan<int> Rest(ReadOnlySpan<int> s) => s.IsEmpty ? s : s.Slice(1);
        static void Inc(Span<int> s)
        {
            foreach (ref int x in s)
                x++;
        }

        static Span<int> Mid(Span<int> s) => s.Slice(1, s.Length - 2);
        W(Sum(a));
        W(Sum(Rest(a)));
        W(Sum(Rest(Rest(a))));
        Inc(a.AsSpan(1));
        W(Sum(a));
        Mid(a)[0] = 9;
        W(a[1]);
        var m = Mid(a.AsSpan());
        m[1] = 7;
        W(m.Length);
        W(Sum(a));
        static int Rec(ReadOnlySpan<int> s) => s.Length == 0 ? 0 : s[0] + Rec(s.Slice(1));
        W(Rec(a));
        W(Sum([4, 5]));
        W(Sum([P(1), P(2)]));
        static ReadOnlySpan<int> Tab() => [5, 6];
        W(Sum(Tab()));
        Console.WriteLine();
    }
}
