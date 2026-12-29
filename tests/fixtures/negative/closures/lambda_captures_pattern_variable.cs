using System;
using System.Collections.Generic;

sealed class Box
{
    public int Value;
}

union Shape(Box, int);

static class Program
{
    static void Main()
    {
        Shape s = new Box();
        if (s is Box box)
        {
            Func<int> f = () => box.Value;
            Console.WriteLine(f());
        }
    }
}
