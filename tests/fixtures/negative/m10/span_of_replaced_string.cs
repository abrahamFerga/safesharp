using System;

static class Program
{
    static int Main()
    {
        string text = 12.ToString();
        ReadOnlySpan<char> span = text;
        text = "x";
        return span.Length + span[0];
    }
}
