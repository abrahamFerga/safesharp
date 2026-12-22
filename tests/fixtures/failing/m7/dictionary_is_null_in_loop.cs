using System;
using System.Collections.Generic;

static class Program
{
    static Dictionary<int, int>? Find() => null;

    static void Main()
    {
        Dictionary<int, int>? ages = Find();
        foreach (int key in ages!.Keys)
        {
            Console.Write(key);
        }
    }
}
