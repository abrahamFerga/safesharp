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
    static int Read(ref Guard guard)
    {
        using var mine = guard;
        return mine.Value;
    }

    static int Main() => 0;
}
