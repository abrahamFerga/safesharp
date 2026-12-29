using System;

static class Program
{
    static ReadOnlySpan<char> Tail(string text) => text.AsSpan(1);

    static int Main()
    {
        return Tail("abc").Length;
    }
}
