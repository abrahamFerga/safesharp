using System;
using System.Diagnostics.Contracts;

interface ICounter
{
    int Next();

    [Pure]
    int Peek() => Next();
}

sealed class Counter : ICounter
{
    public int Next() => 1;
}

static class Program
{
    static int Get<T>(in T counter)
        where T : ICounter => counter.Peek();


    static void Main()
    {
        var counter = new Counter();
        Console.WriteLine(Get(in counter));
    }
}
