using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        Option<int> o = new None();
        Console.WriteLine("before");
        return o.Unwrap();
    }
}
