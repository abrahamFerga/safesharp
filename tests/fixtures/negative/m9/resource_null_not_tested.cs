using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        using var file = FileReader.Open("a", out _);
        var buffer = new byte[4];
        return file.Read(ref buffer, 0, 4, out _);
    }
}
