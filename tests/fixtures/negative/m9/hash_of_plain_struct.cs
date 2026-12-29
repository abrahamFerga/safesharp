using System;
using System.Collections.Generic;

struct P { public int A; }

static class Program
{
    static void Main()
    {
        Console.WriteLine(HashCode.Combine(new P(), 1) == HashCode.Combine(new P(), 1));
    }
}
