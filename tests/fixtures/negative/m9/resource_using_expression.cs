using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        using (FileReader.Open("a", out _))
        {
        }

        return 0;
    }
}
