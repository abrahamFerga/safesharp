using System;

static class Program
{
    static int Main()
    {
        long min = long.MinValue;
        Console.WriteLine(-min);
        return (int)checked(-min);
    }
}
