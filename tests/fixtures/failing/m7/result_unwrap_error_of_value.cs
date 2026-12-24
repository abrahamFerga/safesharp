using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        Result<bool, int> o = new Ok<bool>(true);
        Console.WriteLine("before");
        return o.UnwrapErr();
    }
}
