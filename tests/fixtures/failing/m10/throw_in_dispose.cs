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
        else
        {
            throw new InvalidOperationException("dispose");
        }
    }
}

static class Program
{
    static void Run(bool isLoud)
    {
        using var guard = new Guard();
        guard.IsLoud = isLoud;
        Console.WriteLine("inside");
    }

    static void Main()
    {
        Run(true);
        Run(false);
        Console.WriteLine("after");
    }
}
