using System;
using SafeSharp;

static class Program
{
    static T Same<T>(T value) => value;

    static int Main()
    {
        using var file = Same<FileReader?>(FileReader.Open("a", out _));
        return 0;
    }
}
