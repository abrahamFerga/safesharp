using System;
using System.Collections.Generic;

sealed class Counter
{
    private int _n;

    private void Step() => _n++;

    public void Run()
    {
        Action f = () => _n++;
        Step();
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
