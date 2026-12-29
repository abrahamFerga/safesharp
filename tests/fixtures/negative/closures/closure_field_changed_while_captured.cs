using System;
using System.Collections.Generic;

sealed class Counter
{
    private int _n;

    public void Run()
    {
        Action f = () => _n++;
        _n = 5;
        f();
    }
}

static class Program
{
    static void Main()
    {
        new Counter().Run();
    }
}
