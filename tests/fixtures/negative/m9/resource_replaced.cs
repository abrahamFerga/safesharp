using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        FileReader? file = null;
        for (int i = 0; i < 2; i++)
        {
            file = FileReader.Open("a", out _);
        }

        using var last = file;
        return 0;
    }
}
