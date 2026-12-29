using System;

static class Program
{
    static int Main()
    {
        Span<int> span = [1, 2];
        return span.ToString().Length;
    }
}
