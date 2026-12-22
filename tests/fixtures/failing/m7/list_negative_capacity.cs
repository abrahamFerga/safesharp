using System;
using System.Collections.Generic;

static class Program
{
    static int Negative() => -1;

    static void Main()
    {
        var list = new List<byte>(Negative());
        Console.Write(list.Count);
    }
}
