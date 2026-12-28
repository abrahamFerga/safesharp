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
    static void Reset(ref Guard guard)
    {
        guard = new Guard();
    }

    static int Main() => 0;
}
