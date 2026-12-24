using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        Result<int, bool> o = new Err<bool>(true);
        Console.WriteLine("before");
        return o.Unwrap();
    }
}
