using System;

static class Program
{
    static int Say(int n)
    {
        Console.Write($"{n} ");
        return n;
    }

    static void Show(ReadOnlySpan<int> s)
    {
        foreach (int x in s)
        {
            Console.Write(x);
        }

        Console.WriteLine();
    }

    static void Reverse(Span<int> s)
    {
        for (int i = 0; i < s.Length / 2; i++)
        {
            (s[i], s[s.Length - 1 - i]) = (s[s.Length - 1 - i], s[i]);
        }
    }

    static int Main()
    {
        int[] a = { 1, 2, 3, 4, 5 };
        Span<int> s = a;
        int i = 0;
        int j = 2;
        (s[i], s[j]) = (s[j], s[i]);
        Show(s);
        (s[i], s[i]) = (s[i], s[i]);
        Show(s);
        (s[1], s[1]) = (8, 9);
        Show(s);

        // The index of a target is known before the value, and the assignment to the index comes later.
        (i, s[i]) = (s[0], i);
        Show(s);
        Console.WriteLine(i);
        (s[0], s[1], s[2]) = (s[1], s[2], s[0]);
        Show(s);
        (s[Say(3)], s[Say(4)]) = (Say(6) + s[Say(4)], Say(7) + s[Say(3)]);
        Show(s);
        Reverse(s);
        Show(a);
        Reverse(a.AsSpan(1, 2));
        Show(a);

        // Two spans of one array.
        SafeSharp.Spans.Split(a.AsSpan(), 2, out var left, out var right);
        (left[0], right[0]) = (right[0], left[0]);
        Show(a);

        string[] words = { "a", "b", "c" };
        Span<string> w = words;
        (w[0], w[2]) = (w[2], w[0]);
        (w[1], w[1]) = (w[1], w[1]);
        Console.WriteLine($"{words[0]}{words[1]}{words[2]}");

        (int, string?)[] pairs = { (1, "x"), (2, null) };
        Span<(int, string?)> p = pairs;
        (p[0], p[1]) = (p[1], p[0]);
        (p[0].Item1, p[1].Item1) = (p[1].Item1, p[0].Item1);
        Console.WriteLine($"{pairs[0].Item1}{pairs[0].Item2 ?? "-"}{pairs[1].Item1}{pairs[1].Item2 ?? "-"}");

        int?[] n = { 1, null };
        Span<int?> o = n;
        (o[0], o[1]) = (o[1], o[0]);
        Console.WriteLine($"{(n[0].HasValue ? 1 : 0)}{n[1]!.Value}");
        return 0;
    }
}
