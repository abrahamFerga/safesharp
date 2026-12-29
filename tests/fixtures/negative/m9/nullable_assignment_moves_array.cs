using System;

static class Q { public static int? First(int?[] a) => a[1]; }

static class Program
{
    static void Main()
    {
        var a = new int?[2];
        int r = a[0] ??= 3;
        a[0] ??= Q.First(a);
        Console.WriteLine(r);
    }
}
