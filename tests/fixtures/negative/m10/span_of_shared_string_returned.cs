using System;
using SafeSharp;

static class Program
{
    static ReadOnlySpan<char> Rest(in Shared<string> text) => text.Value.AsSpan(1);

    static int Main()
    {
        var text = new Shared<string>("text");
        return Rest(in text).Length;
    }
}
