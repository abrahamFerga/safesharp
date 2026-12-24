using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var file = FileReader.Open("a", out _);
        if (file == null)
        {
            return 1;
        }

        using var same = file;
        return 0;
    }
}
