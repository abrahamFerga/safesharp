using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        using var file = FileReader.Open("a", out _);
        if (file != null)
        {
            file.Dispose();
        }

        return 0;
    }
}
