using System;

static class Box<T>
{
    public static readonly int Value = 1;
}

static class Program
{
    static void Main()
    {
        Console.WriteLine(Box<int>.Value);
    }
}
