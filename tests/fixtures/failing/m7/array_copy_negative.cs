using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        Console.WriteLine("before");
        int[] a = { 1, 2, 3 };
        Array.Copy(a, 0, a, -n, 1);
    }
}
