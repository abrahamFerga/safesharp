using System;

static class Program
{
    static int Replace(ref int[] a)
    {
        a = new int[3];
        return 1;
    }

    static void Main()
    {
        int n = 1;
        int[] a = { n };
        Array.Fill(a, Replace(ref a));
    }
}
