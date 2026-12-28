using System;
using SafeSharp;

static class Program
{
    static int Main()
    {
        var number = new AtomicLong(5);
        Console.WriteLine(number.Read());
        Console.WriteLine(number.Add(3));
        Console.WriteLine(number.Add(-10));
        Console.WriteLine(number.Exchange(long.MaxValue));
        Console.WriteLine(number.Add(1));
        Console.WriteLine(number.CompareExchange(7, 0));
        Console.WriteLine(number.CompareExchange(7, long.MinValue));
        Console.WriteLine(number.Read());

        var work = new Work();
        Threads.Run(4, in work, in number);
        Console.WriteLine(number.Read());
        return 0;
    }
}

/// <summary>Half of the threads add, and the others do it with a comparison.</summary>
struct Work : IWork<AtomicLong>
{
    public void Run(int thread, in AtomicLong number)
    {
        for (int i = 0; i < 1000; i++)
        {
            if (thread % 2 == 0)
            {
                number.Add(1);
                continue;
            }

            long seen = number.Read();
            while (number.CompareExchange(seen + 1, seen) != seen)
            {
                seen = number.Read();
            }
        }
    }
}
