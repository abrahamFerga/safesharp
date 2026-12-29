using System;
using System.Collections.Generic;

sealed class C { private int _f; private int _g; public ref int F => ref _f; public ref int G => ref _g; }

static class Program
{
    static void Main()
    {
        var c = new C();
        (c.F, c.G) = (1, 2);
        Console.WriteLine(c.F + c.G);
    }
}
