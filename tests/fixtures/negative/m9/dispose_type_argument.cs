using System;

sealed class Guard : IDisposable
{
    public int Value;

    public void Dispose()
    {
        Value = 0;
    }
}

static class Program
{
    static int Count<T>(in T value) => 1;

    static int Main()
    {
        using var guard = new Guard();
        return Count(in guard);
    }
}
