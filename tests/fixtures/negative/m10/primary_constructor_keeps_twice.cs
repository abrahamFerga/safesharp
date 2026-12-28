using System;
using System.Diagnostics.Contracts;

sealed class Counter(int start)
{
    private int _count = start;

    public int Next() => start + ++_count;
}

static class Program
{

    static void Main()
    {
        Console.WriteLine(new Counter(1).Next());
    }
}
