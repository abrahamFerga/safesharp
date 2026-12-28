using System;
using System.Collections.Generic;

static class Program
{


    static void Main()
    {
        int i = 0;
    again:
        i++;
        if (i < 3)
        {
            goto again;
        }

        Console.WriteLine(i);
    }
}
