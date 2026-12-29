using System;

static class Program
{
    static int Main()
    {
        ReadOnlySpan<char> span = "abc";
        return span.StartsWith("ab") ? 1 : 0;
    }
}
