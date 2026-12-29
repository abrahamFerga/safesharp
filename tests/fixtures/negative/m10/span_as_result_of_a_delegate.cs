using System;

delegate Span<int> Part(int[] array);

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        return a.Length;
    }
}
