using System;

static class Program
{
    static int Main()
    {
        Span<int> span = stackalloc int[16385];
        return span[0];
    }
}
