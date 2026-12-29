using System;
using SafeSharp;

sealed class Guard : IDisposable
{
    public void Dispose()
    {
        Console.WriteLine("end");
    }
}

struct Both
{
    public Shared<string>? Name;
    public Guard? Guard;
}

static class Program
{
    static int Main()
    {
        Both both = default;
        both.Name = new Shared<string>("a");
        return 0;
    }
}
