using System;

sealed class Guard : IDisposable
{
    public int Value;

    public void Dispose()
    {
        Value = 0;
    }
}

sealed class Holder
{
    public Guard? Part;
}

static class Program
{
    static int Main() => 0;
}
