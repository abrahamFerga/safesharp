using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        int[] first = [1];
        int[] all = [..first, 2];
        Console.WriteLine(all.Length);
    }
}
