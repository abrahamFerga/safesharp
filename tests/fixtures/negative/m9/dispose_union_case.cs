using System;

sealed class Guard : IDisposable
{
    public void Dispose()
    {
    }
}

union Content(Guard, int);

static class Program
{
    static int Main() => 0;
}
