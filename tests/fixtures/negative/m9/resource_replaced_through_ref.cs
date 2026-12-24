using System;
using SafeSharp;

static class Program
{
    static void Open(ref FileReader? file)
    {
        file = FileReader.Open("a", out _);
    }

    static int Main() => 0;
}
