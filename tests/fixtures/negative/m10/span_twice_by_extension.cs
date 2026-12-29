using System;

static class X
{
    public static Span<int> Tail(this Span<int> s) => s.Slice(1);
}

static class Program
{
    static void Main()
    {
        int[] a = [1, 2, 3];
        var x = a.AsSpan().Tail();
        var y = a.AsSpan().Tail();
        x[0] = 1;
        y[0] = 2;
        Console.WriteLine();
    }
}
