using System;

static class Program
{
    static int Count(ReadOnlySpan<(int, string)> items) => items.Length;

    static int Main()
    {
        return Count(new (int, string)[] { (1, "a") });
    }
}
