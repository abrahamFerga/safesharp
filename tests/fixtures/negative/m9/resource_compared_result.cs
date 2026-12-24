using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        return FileReader.Open("a", out _) == null ? 1 : 0;
    }
}
