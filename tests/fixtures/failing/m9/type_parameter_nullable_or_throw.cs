using System;

static class Program
{
    static T Need<T>(T? v) => v ?? throw new InvalidOperationException("none");

    static void Main()
    {
        Console.WriteLine(Need<int?>(3) == 3);
        Console.WriteLine(Need<int?>(null) == 3);
    }
}
