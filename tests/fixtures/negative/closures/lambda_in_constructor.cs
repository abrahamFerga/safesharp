using System;
using System.Collections.Generic;

sealed class Holder
{
    public int Value;

    public Holder()
    {
        Action f = () => Step();
        f();
    }

    private void Step()
    {
        Value++;
    }
}

static class Program
{
    static void Main()
    {
        Console.WriteLine(new Holder().Value);
    }
}
