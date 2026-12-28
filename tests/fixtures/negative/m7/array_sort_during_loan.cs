using System;

static class Program
{
    static void Main()
    {
        int n = 1;
        int[] a = { n };
        ref int first = ref a[0];
        Array.Sort(a);
        Console.WriteLine(first);
    }
}
