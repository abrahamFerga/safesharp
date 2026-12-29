using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2 };
        foreach (ref int x in a)
        {
            x++;
        }
        return a[0];
    }
}
