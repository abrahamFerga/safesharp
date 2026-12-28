using System;

static class Program
{
    static int Main()
    {
        string? text = Console.ReadLine();
        return (text ?? throw new ArgumentNullException("text")).Length;
    }
}
