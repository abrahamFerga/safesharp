using System;
using System.Collections.Generic;

sealed class Holder
{
    public int Value;

    public Holder()
    {
        Action f = () => Value++;
        f();
    }
}

static class Program
{
    static void Main()
    {
        Console.WriteLine(new Holder().Value);
    }
}
