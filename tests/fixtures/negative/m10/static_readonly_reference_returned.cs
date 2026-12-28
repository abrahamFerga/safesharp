using System;

static class Program
{
    static readonly int Value = 1;

    static ref readonly int Get() => ref Value;

    static void Main()
    {
        Console.WriteLine(Get());
    }
}
