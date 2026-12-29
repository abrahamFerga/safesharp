using System;
using System.Collections.Generic;

static class Program
{
    static void Both(Action f, Action g)
    {
        f();
        g();
    }

    static void Outer(Action f) => Both(f, f);

    static void Main()
    {
        int n = 0;
        Outer(() => n++);
        Console.WriteLine(n);
    }
}
