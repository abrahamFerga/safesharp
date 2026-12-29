using System;
using System.Collections.Generic;

sealed class Holder
{
    public Func<int> F = () => 1;
}

static class Program
{
    static void Main()
    {
        new Holder();
    }
}
