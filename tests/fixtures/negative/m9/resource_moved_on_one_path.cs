using System;
using SafeSharp;

static class Program
{
    static int Use(in FileReader file) => 1;

    static FileReader? Pass(bool give)
    {
        var file = FileReader.Open("a", out _);
        if (give)
        {
            return file;
        }

        return null;
    }

    static int Main() => 0;
}
