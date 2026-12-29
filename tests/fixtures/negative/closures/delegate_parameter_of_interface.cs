using System;
using System.Collections.Generic;

interface IRun
{
    void Run(Action f);
}

static class Program
{
    static void Main()
    {
        Console.WriteLine(1);
    }
}
