using System;

static class X
{
    public static Span<int> Mid(this int[] a) => a.AsSpan(1);
}

static class Program
{
    static void Main()
    {
        int[] a = [1, 2, 3];
        var x = a.Mid();
        a[1] = 4;
        x[0] = 1;
        Console.WriteLine();
    }
}
