using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        var list = new List<byte>();
        Console.Write(list.EnsureCapacity(5));
        list.EnsureCapacity(-1);
    }
}
