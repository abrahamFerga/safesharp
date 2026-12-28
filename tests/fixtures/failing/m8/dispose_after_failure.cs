using System;

/// <summary>.NET disposes the object after the failure, so this has no output there, see ADR-0058.</summary>
sealed class Guard : IDisposable
{
    public int Value = 1;

    public void Dispose()
    {
        if (Value == 1)
        {
            Console.WriteLine("closed");
        }
    }
}

static class Program
{
    static void Main()
    {
        using (var first = new Guard())
        {
            Console.WriteLine("first");
        }

        using var guard = new Guard();
        guard.Value = 0;
        Console.WriteLine(1 / guard.Value);
    }
}
