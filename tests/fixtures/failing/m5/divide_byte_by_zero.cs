using System;

static class Program
{
    static byte Get() => 0;
    static int Main()
    {
        byte a = 5, b = Get();
        Console.Write("before ");
        a /= b;
        return a;
    }
}
