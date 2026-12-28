using System;

static class Program
{
    static void Sort(in int[] a) => Array.Sort(a);

    static void Main()
    {
        int n = 1;
        int[] a = { n };
        Sort(in a);
    }
}
