using System;

static class Program
{
    static int[] Take(int[] a) => a;

    static void Main()
    {
        int n = 1;
        int[] a = { n };
        int[] b = Take(a);
        Array.Sort(a);
        Console.WriteLine(b[0]);
    }
}
