using System;
using SafeSharp;

static class Program
{
    static FileReader Same(in FileReader file) => file;

    static int Twice(in FileReader file)
    {
        using var same = Same(in file);
        return 0;
    }

    static int Main() => 0;
}
