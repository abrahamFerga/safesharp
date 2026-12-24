using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var file = FileReader.Open("a", out _);
        return file == null ? 1 : 0;
    }
}
