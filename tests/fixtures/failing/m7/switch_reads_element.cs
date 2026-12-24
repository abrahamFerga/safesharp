using System;

static class Program
{
    static int Main()
    {
        Console.WriteLine("before");
        string[] a = { "x" };
        switch (a[1])
        {
            case null: return 1;
            default: return 2;
        }
    }
}
