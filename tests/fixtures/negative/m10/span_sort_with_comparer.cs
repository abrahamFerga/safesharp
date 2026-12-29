using System;

static class Program
{
    static int Main()
    {
        string[] words = { "b", "a" };
        words.AsSpan().Sort(StringComparer.Ordinal);
        return words.Length;
    }
}
