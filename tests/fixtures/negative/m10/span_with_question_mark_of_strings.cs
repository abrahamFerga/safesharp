using System;

static class Program
{
    static int Main()
    {
        string[] texts = { "a" };
        Span<string?> span = texts;
        span[0] = null;
        return texts[0].Length;
    }
}
