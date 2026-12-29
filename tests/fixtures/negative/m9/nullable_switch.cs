using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        int? x = 1;
        switch (x)
        {
            case null: Console.WriteLine("null"); break;
            default: Console.WriteLine("value"); break;
        }
    }
}
