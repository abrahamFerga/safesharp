using System;
using SafeSharp;

sealed class Guard : IDisposable
{
    public void Dispose()
    {
        Console.WriteLine("end");
    }
}

static class Program
{
    static int Main()
    {
        var guard = new Shared<Guard>(new Guard());
        return 0;
    }
}
