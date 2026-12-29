using System;
using SafeSharp;

interface ICounter
{
    int Next();
}

sealed class Counter : ICounter
{
    private int _value;

    public int Next()
    {
        _value++;
        return _value;
    }
}

static class Program
{
    static int Main()
    {
        var counter = new Shared<ICounter>(new Counter());
        Console.WriteLine(counter.Value.Next());
        return 0;
    }
}
