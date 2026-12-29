using System;

static class Program
{
    static int Main()
    {
        ReadOnlySpan<char> span = default;
        for (int i = 0; i < 2; i++)
        {
            span = i.ToString();
        }
        return span.Length;
    }
}
