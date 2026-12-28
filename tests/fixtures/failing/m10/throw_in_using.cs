using System;

sealed class Guard : IDisposable
{
    public bool IsLoud = true;

    public void Dispose()
    {
        if (IsLoud)
        {
            Console.WriteLine("closed");
        }
    }
}

static class Program
{
    static int Check(in Guard guard, int value) => value > 1 ? value : throw new ArgumentException("small");

    static void Main()
    {
        using (var first = new Guard())
        {
            Console.WriteLine(Check(in first, 2));
        }

        using var guard = new Guard();
        guard.IsLoud = false; // .NET disposes it after the failure.
        Console.WriteLine(Check(in guard, 1));
    }
}
