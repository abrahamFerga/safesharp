using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        int[] a = { n };
        long[] b = { n };
        Array.Copy(a, b, 1);
    }
}
