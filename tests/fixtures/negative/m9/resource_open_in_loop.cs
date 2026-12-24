using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        for (int i = 0; i < 2; i++)
        {
            var file = FileReader.Open("a", out _);
            if (i == 1)
            {
                break;
            }
        }

        return 0;
    }
}
