using System;
using System.Collections.Generic;

static class Program
{
    static void Both(Action f, ref int n)
    {
        n = 5;
        f();
    }

    static void Main()
    {
        int n = 1;
        Both(() => n++, ref n);
    }
}
