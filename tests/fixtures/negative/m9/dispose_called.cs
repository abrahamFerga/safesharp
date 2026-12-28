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
    static int Main()
    {
        using var guard = new Guard();
        guard.Dispose();
        return guard.Value;
    }
}
