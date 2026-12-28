using System;
using System.Diagnostics.Contracts;

static class Extensions
{
    extension(int number)
    {
        public int Twice() => number * 2;
    }
}

static class Program
{

    static void Main()
    {
        Console.WriteLine(2.Twice());
    }
}
