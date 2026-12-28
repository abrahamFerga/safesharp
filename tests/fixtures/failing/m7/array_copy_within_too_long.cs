using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        Console.WriteLine("before");
        int[] a = { 1, 2, 3 };
        Array.Copy(a, 1, a, 0, n + 1);
        Console.WriteLine(a[1]);
        Array.Copy(a, 1, a, 0, n + 2);
    }
}
