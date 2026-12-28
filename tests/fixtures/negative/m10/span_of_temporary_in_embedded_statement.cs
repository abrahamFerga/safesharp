using System;

static class Program
{
    static int Main()
    {
        int n = 3;
        ReadOnlySpan<char> span = "abc";
        if (n > 2)
            span = n.ToString();
        return span.Length;
    }
}
