using System;

static class Program
{
    static T At<T>(in T[] items, int i) where T : unmanaged => items[i];
    static int Main()
    {
        var a = new long[2];
        Console.Write("before ");
        return (int)At(in a, 2);
    }
}
