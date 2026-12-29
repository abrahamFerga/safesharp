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
        int[] a = [3, 1, 2];
        static void Srt(Span<int> s)
        {
            static void Sw(Span<int> q, int i, int j) => (q[i], q[j]) = (q[j], q[i]);
            for (int i = 0; i < s.Length; i++)
                for (int j = i + 1; j < s.Length; j++)
                    if (s[j] < s[i])
                        Sw(s, i, j);
        }

        Srt(a);
        W(a[0] * 100 + a[1] * 10 + a[2]);
        Console.WriteLine();
    }
}
