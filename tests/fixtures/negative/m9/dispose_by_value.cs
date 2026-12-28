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
    static int Take(Guard guard) => guard.Value;

    static int Main() => 0;
}
