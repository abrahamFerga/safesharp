using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        Console.WriteLine("before");
        int[] a = { 1, 2, 3 };
        var b = new int[2];
        Array.Copy(a, b, n + 1);
        Console.WriteLine(b[1]);
        Array.Copy(a, b, n + 2);
    }
}
