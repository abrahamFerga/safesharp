using System;

static class Program
{
    static void Copy(ref int[] a, ref int[] b) => Array.Copy(a, b, 1);

    static void Main()
    {
        int n = 1;
        int[] a = { n };
        Copy(ref a, ref a);
    }
}
