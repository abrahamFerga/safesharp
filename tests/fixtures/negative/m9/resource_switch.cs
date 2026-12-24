using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        using var file = FileReader.Open("a", out _);
        switch (file)
        {
            case null:
                return 1;
            default:
                return 0;
        }
    }
}
