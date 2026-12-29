using System;
using System.Collections.Generic;

record struct P(int X, string? S);

static class Program
{
    static void Main()
    {
        {
            P? p = null; Console.WriteLine(p == null); Console.WriteLine(null != p); p = new P(1, "a"); Console.WriteLine(p == null); Console.WriteLine(p != null); if (p != null) { Console.WriteLine(p.Value.X); } (int, P?) u = (1, null); Console.WriteLine(u == (1, null));
        }

        {
            (int, int)? t = null, u = (1, 2); Console.WriteLine(t == u); Console.WriteLine(u == (1, 2)); Console.WriteLine((1, 3) != u); Console.WriteLine(t == (0, 0)); Console.WriteLine(t != null); var r = (1, 2); Console.WriteLine(u == r); (int, (int, string?)?) v = (1, (2, null)); Console.WriteLine(v == (1, (2, null))); Console.WriteLine((1, u) == (1, u)); Console.WriteLine((1, t) == (1, u)); Console.WriteLine((1, u) == (1, (1, 2))); Console.WriteLine((1, u) == (1, null)); (double, int)? n = (double.NaN, 1); Console.WriteLine(n == n); (int?, int)? o = (null, 1); Console.WriteLine(o == (null, 1)); } int k = 0;
        (int, int)? w = null;
        Console.WriteLine($"{w == (k++, 1)} {k}");
    }
}
