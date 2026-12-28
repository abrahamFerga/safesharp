using System;
using System.Diagnostics.Contracts;

interface IZero
{
    static int Zero() => 0;
}

static class Program
{

    static void Main()
    {
        Console.WriteLine(IZero.Zero());
    }
}
