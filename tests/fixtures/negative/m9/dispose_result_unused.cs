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
    static Guard Make() => new Guard();

    static int Main()
    {
        Make();
        return 0;
    }
}
