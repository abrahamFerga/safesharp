using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        using var file = FileReader.Open("a", out _);
        using var same = file;
        return 0;
    }
}
