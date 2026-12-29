using System;

interface IWork
{
    void Do();
}

sealed class Guard : IWork, IDisposable
{
    public void Do() { }

    public void Dispose() { Console.WriteLine("disposed"); }
}

static class Program
{
    static void Main()
    {
        IWork work = new Guard();
        work.Do();
    }
}
