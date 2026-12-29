using System;

static class Program
{
    static int Main()
    {
        ReadOnlySpan<char> span = "abc";
        Console.WriteLine(span);
        return 0;
    }
}
