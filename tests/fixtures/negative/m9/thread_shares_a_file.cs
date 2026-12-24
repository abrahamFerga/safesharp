using System;
using SafeSharp;

struct Read : IWork<FileReader>
{
    public void Run(int thread, in FileReader shared)
    {
        Console.WriteLine(thread);
    }
}

static class Program
{
    static int Main() => 0;
}
