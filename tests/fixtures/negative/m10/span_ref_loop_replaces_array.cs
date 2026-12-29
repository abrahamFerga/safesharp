using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2 };
        foreach (ref int x in a.AsSpan())
        {
            a = new int[3];
            x = 1;
        }
        return a.Length;
    }
}
