using System;

static class Program
{
    static void Main()
    {
        int[] a = [1, 2];
        static Span<int> Mid(Span<int> s) => s.Slice(1);
        var m = Mid(a);
        a[0] = 3;
        m[0] = 1;
        Console.WriteLine();
    }
}
