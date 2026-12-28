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
    static Guard Make()
    {
        using var guard = new Guard();
        return guard;
    }

    static int Main() => 0;
}
