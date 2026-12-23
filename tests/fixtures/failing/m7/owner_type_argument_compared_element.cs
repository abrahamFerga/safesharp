using System;

static class Program
{
    static bool IsMissing<T>(in T?[] values, int i) => values[i] == null;

    static int Main()
    {
        var numbers = new int[2];
        Console.WriteLine(IsMissing<int>(in numbers, 1));
        Console.WriteLine(IsMissing<int>(in numbers, 2));
        return 0;
    }
}
