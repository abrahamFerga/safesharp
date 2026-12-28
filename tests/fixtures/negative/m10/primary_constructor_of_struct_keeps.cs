using System;
using System.Diagnostics.Contracts;

struct Size(int width)
{
    public int Double() => width * 2;
}

static class Program
{

    static void Main()
    {
        Console.WriteLine(new Size(2).Double());
    }
}
