using System;
using System.Diagnostics.Contracts;

interface ICounter
{
    int Next();

    int NextTwo() => Next() + Next();
}

struct Counter : ICounter
{
    public int Count;

    public int Next() => ++Count;
}

static class Program
{
    static int Get<T>(ref T counter)
        where T : ICounter => counter.NextTwo();


    static void Main()
    {
        var counter = new Counter();
        Console.WriteLine(Get(ref counter) + counter.Count);
    }
}
