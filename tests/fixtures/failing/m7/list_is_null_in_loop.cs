using System;
using System.Collections.Generic;

static class Program
{
    static List<int>? Find() => null;

    static void Main()
    {
        List<int>? list = Find();
        foreach (int i in list!)
        {
            Console.Write(i);
        }
    }
}
