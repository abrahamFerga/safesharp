using System;

static class Program
{
    static void Main()
    {
        string text = "abc";
        ReadOnlySpan<char> span = text.AsSpan(text.Length + 1);
        Console.WriteLine(span.Length);
    }
}
