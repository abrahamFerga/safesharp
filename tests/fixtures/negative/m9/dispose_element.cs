using System;
using System.Collections.Generic;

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
        var guards = new List<Guard>();
        return guards.Count;
    }
}
