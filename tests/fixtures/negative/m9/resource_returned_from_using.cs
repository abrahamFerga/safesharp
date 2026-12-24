using System;
using SafeSharp;

static class Program
{
    static FileReader? Make()
    {
        using var file = FileReader.Open("a", out _);
        return file;
    }

    static int Main() => 0;
}
