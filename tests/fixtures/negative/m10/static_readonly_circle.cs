using System;

static class First
{
    public static readonly int Value = Second.Value + 1;
}

static class Second
{
    public static readonly int Value = First.Value + 10;
}

static class Program
{
    static void Main()
    {
        Console.WriteLine(Second.Value);
        Console.WriteLine(First.Value);
    }
}
