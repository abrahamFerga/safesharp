using System;
using System.Diagnostics;

static class Program
{
    static int Main()
    {
        long ticks = Environment.TickCount64;
        long start = Stopwatch.GetTimestamp();
        var watch = new Stopwatch();
        Console.WriteLine(watch.IsRunning);
        Console.WriteLine(watch.ElapsedTicks + watch.ElapsedMilliseconds);
        watch.Start();
        watch.Start();
        long previous = 0;
        while (watch.ElapsedMilliseconds < 30)
        {
            long now = watch.ElapsedTicks;
            if (now < previous)
            {
                return 1;
            }

            previous = now;
        }

        watch.Stop();
        long elapsed = watch.ElapsedTicks;
        Console.WriteLine(watch.IsRunning);
        Console.WriteLine(elapsed == watch.ElapsedTicks && elapsed >= previous);
        Console.WriteLine(watch.ElapsedMilliseconds == elapsed * 1000 / Stopwatch.Frequency);
        Console.WriteLine(Stopwatch.GetTimestamp() - start >= elapsed);
        Console.WriteLine(Environment.TickCount64 - ticks >= 10 && ticks > 0);
        watch.Start();
        Console.WriteLine(watch.ElapsedTicks >= elapsed);
        watch.Restart();
        Console.WriteLine(watch.IsRunning && watch.ElapsedTicks < Stopwatch.Frequency * 60);
        watch.Reset();
        Console.WriteLine(watch.IsRunning);
        Console.WriteLine(Stopwatch.StartNew().IsRunning);
        Console.WriteLine(Environment.ProcessorCount >= 1);
        return watch.ElapsedTicks == 0 ? 0 : 2;
    }
}
