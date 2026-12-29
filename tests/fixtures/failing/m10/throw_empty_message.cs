using System;

static class Program
{
    static string? Find(int number) => number == 1 ? "" : null;

    static void Main()
    {
        throw new ArgumentException(Find(1), Find(2));
    }
}
