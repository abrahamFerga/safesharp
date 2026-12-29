using System;
using System.Collections.Generic;

sealed class Holder
{
    public (string, int) Pair;
}

static class Program
{
    static void Main()
    {
        Console.WriteLine(new Holder().Pair.Item1);
    }
}
