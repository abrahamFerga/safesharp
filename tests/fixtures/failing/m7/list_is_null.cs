using System;
using System.Collections.Generic;

static class Program
{
    static List<int>? Find() => null;

    static int Next()
    {
        Console.Write("next ");
        return 1;
    }

    static void Main()
    {
        List<int>? list = Find();
        list!.Add(Next());
    }
}
