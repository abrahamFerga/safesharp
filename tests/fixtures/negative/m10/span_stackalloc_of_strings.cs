using System;

static class Program
{
    static int Main()
    {
        Span<string?> span = stackalloc string?[2];
        return span.Length;
    }
}
