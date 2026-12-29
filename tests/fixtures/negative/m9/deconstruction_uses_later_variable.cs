using System;

static class Q { public static (int, int) Pair(out int i) { i = 5; return (i, i + 1); } }

static class Program
{
    static void Main()
    {
        var ((a, b), c) = (Q.Pair(out var q), q);
        Console.WriteLine(a + b + c);
    }
}
