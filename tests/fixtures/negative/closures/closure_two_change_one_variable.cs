using System;
using System.Collections.Generic;

static class Program
{
    static void Main()
    {
        int n = 1;
        Action f = () => n++;
        Action g = () => n--;
        f();
        g();
    }
}
