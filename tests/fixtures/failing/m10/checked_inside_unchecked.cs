using System;

static class Program
{
    static int Main()
    {
        int max = int.MaxValue;
        Console.WriteLine(unchecked(max + 1));
        return unchecked(checked(max + 1) + 0);
    }
}
