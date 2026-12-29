using System;

sealed class Guard : IDisposable
{
    private Guard? _other;

    public void Dispose()
    {
        _other = this;
    }
}

static class Program
{
    static int Main() => 0;
}
