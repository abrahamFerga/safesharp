using System;

static class Program
{
    static int Main()
    {
        int[] a = { 1, 2, 3 };
        ReadOnlySpan<int> span = a;
        Action clear = () => a.AsSpan(1).Clear();
        clear();
        return span[1];
    }
}
