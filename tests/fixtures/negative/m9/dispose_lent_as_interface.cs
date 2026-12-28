using System;

interface IWork
{
    void Do();
}

sealed class Guard : IWork, IDisposable
{
    public void Do() { }

    public void Dispose() { }
}

static class Program
{
    static bool IsGuard(in IWork work) => work is Guard;

    static void Main() { }
}
